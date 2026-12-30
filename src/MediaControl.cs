using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Chengyu
{
    // Native Windows 10/11 SMTC integration supporting multiple simultaneous audio sources
    // (NetEase, QQ Music, Soda Music, Spotify, Edge/Chrome browser media) with user-selectable binding.
    internal static class MediaControl
    {
        static GlobalSystemMediaTransportControlsSessionManager manager;
        static string selectedSourceId = "auto";
        static string lastArtKey = "";
        static string lastArtData = "";

        [DllImport("user32.dll")]
        static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        static Task<T> AwaitOp<T>(IAsyncOperation<T> op)
        {
            var tcs = new TaskCompletionSource<T>();
            if (op == null) { tcs.TrySetResult(default(T)); return tcs.Task; }
            op.Completed = delegate(IAsyncOperation<T> info, AsyncStatus status) {
                try
                {
                    if (status == AsyncStatus.Completed) tcs.TrySetResult(info.GetResults());
                    else if (status == AsyncStatus.Canceled) tcs.TrySetCanceled();
                    else tcs.TrySetException(info.ErrorCode ?? new Exception("WinRT async operation failed."));
                }
                catch (Exception ex) { tcs.TrySetException(ex); }
            };
            return tcs.Task;
        }

        static async Task<GlobalSystemMediaTransportControlsSessionManager> GetManagerAsync()
        {
            if (manager != null) return manager;
            try { manager = await AwaitOp(GlobalSystemMediaTransportControlsSessionManager.RequestAsync()); }
            catch { manager = null; }
            return manager;
        }

        public static void SelectSource(string sourceId)
        {
            selectedSourceId = String.IsNullOrEmpty(sourceId) ? "auto" : sourceId;
        }

        static string FriendlyAppName(string aumid)
        {
            if (String.IsNullOrEmpty(aumid)) return "系统媒体";
            string low = aumid.ToLowerInvariant();
            if (low.Contains("cloudmusic") || low.Contains("netease")) return "网易云音乐";
            if (low.Contains("qqmusic")) return "QQ 音乐";
            if (low.Contains("sodamusic") || low.Contains("qishui")) return "汽水音乐";
            if (low.Contains("kugou")) return "酷狗音乐";
            if (low.Contains("kuwo")) return "酷我音乐";
            if (low.Contains("spotify")) return "Spotify";
            if (low.Contains("applemusic")) return "Apple Music";
            if (low.Contains("msedge") || low.Contains("edge")) return "Edge 浏览器";
            if (low.Contains("chrome")) return "Chrome 浏览器";
            if (low.Contains("firefox")) return "Firefox 浏览器";
            if (low.Contains("bilibili")) return "哔哩哔哩";
            if (low.Contains("potplayer")) return "PotPlayer";
            if (low.Contains("vlc")) return "VLC 播放器";
            if (low.Contains("foobar")) return "Foobar2000";
            if (low.Contains("zune") || low.Contains("mediaplayer")) return "媒体播放器";
            string clean = aumid;
            int bang = clean.IndexOf('!');
            if (bang > 0) clean = clean.Substring(0, bang);
            int slash = clean.LastIndexOfAny(new[] { '\\', '/' });
            if (slash >= 0) clean = clean.Substring(slash + 1);
            if (clean.StartsWith("electron.app.", StringComparison.OrdinalIgnoreCase))
                clean = clean.Substring("electron.app.".Length);
            if (clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                clean = clean.Substring(0, clean.Length - 4);
            return clean.Length > 18 ? clean.Substring(0, 18) : clean;
        }

        static async Task<string> ReadArtworkAsync(IRandomAccessStreamReference thumbRef, string key)
        {
            if (thumbRef == null) return "";
            if (key == lastArtKey && lastArtData.Length > 0) return lastArtData;
            try
            {
                using (var stream = await AwaitOp(thumbRef.OpenReadAsync()))
                {
                    ulong rawSize = stream.Size;
                    if (rawSize == 0 || rawSize > 8 * 1024 * 1024) return "";
                    uint len = (uint)rawSize;
                    byte[] rawBytes = new byte[len];
                    using (var input = stream.GetInputStreamAt(0))
                    using (var reader = new DataReader(input))
                    {
                        uint loaded = await AwaitOp(reader.LoadAsync(len));
                        if (loaded == 0) return "";
                        if (loaded < len) rawBytes = new byte[loaded];
                        reader.ReadBytes(rawBytes);
                    }
                    using (var srcMs = new MemoryStream(rawBytes))
                    using (Image raw = Image.FromStream(srcMs))
                    {
                        int target = 160;
                        using (var bmp = new Bitmap(target, target))
                        using (var g = Graphics.FromImage(bmp))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.Clear(Color.Black);
                            int side = Math.Min(raw.Width, raw.Height);
                            int sx = (raw.Width - side) / 2;
                            int sy = (raw.Height - side) / 2;
                            g.DrawImage(raw, new Rectangle(0, 0, target, target), new Rectangle(sx, sy, side, side), GraphicsUnit.Pixel);
                            using (var outMs = new MemoryStream())
                            {
                                bmp.Save(outMs, ImageFormat.Jpeg);
                                lastArtKey = key;
                                lastArtData = "data:image/jpeg;base64," + Convert.ToBase64String(outMs.ToArray());
                                return lastArtData;
                            }
                        }
                    }
                }
            }
            catch { return ""; }
        }

        static GlobalSystemMediaTransportControlsSession PickSession(
            GlobalSystemMediaTransportControlsSessionManager mgr,
            IReadOnlyList<GlobalSystemMediaTransportControlsSession> all)
        {
            if (all == null || all.Count == 0) return null;
            if (selectedSourceId != "auto" && selectedSourceId != "local")
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (String.Equals(all[i].SourceAppUserModelId ?? "", selectedSourceId, StringComparison.OrdinalIgnoreCase))
                        return all[i];
                }
            }
            var cur = mgr.GetCurrentSession();
            if (cur != null) return cur;
            for (int i = 0; i < all.Count; i++)
            {
                var info = all[i].GetPlaybackInfo();
                if (info != null && info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    return all[i];
            }
            return all[0];
        }

        public static async Task<object> ReadAsync()
        {
            try
            {
                var mgr = await GetManagerAsync();
                if (mgr == null) return new { active = false, selected = selectedSourceId, sessions = new object[0] };

                var all = mgr.GetSessions();
                var list = new List<object>();
                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (all != null)
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        var s = all[i];
                        var pinfo = s.GetPlaybackInfo();
                        var st = pinfo != null ? pinfo.PlaybackStatus : GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;
                        if (st == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed) continue;
                        string sid = (s.SourceAppUserModelId ?? ("session-" + i)).Trim();
                        if (!seenIds.Add(sid)) continue;
                        string sTitle = "", sArtist = "";
                        try
                        {
                            var sp = await AwaitOp(s.TryGetMediaPropertiesAsync());
                            if (sp != null) { sTitle = (sp.Title ?? "").Trim(); sArtist = (sp.Artist ?? "").Trim(); }
                        }
                        catch { }
                        list.Add(new
                        {
                            id = sid,
                            appName = FriendlyAppName(sid),
                            title = sTitle,
                            artist = sArtist,
                            playing = st == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                        });
                    }
                }

                if (selectedSourceId == "local")
                    return new { active = false, selected = "local", sessions = list.ToArray() };

                var session = PickSession(mgr, all);
                if (session == null)
                    return new { active = false, selected = selectedSourceId, sessions = list.ToArray() };

                var info = session.GetPlaybackInfo();
                var status = info != null ? info.PlaybackStatus : GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;
                if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed)
                    return new { active = false, selected = selectedSourceId, sessions = list.ToArray() };

                var props = await AwaitOp(session.TryGetMediaPropertiesAsync());
                if (props == null)
                    return new { active = false, selected = selectedSourceId, sessions = list.ToArray() };

                string title = (props.Title ?? "").Trim();
                string artist = (props.Artist ?? "").Trim();
                string album = (props.AlbumTitle ?? "").Trim();
                string app = (session.SourceAppUserModelId ?? "").Trim();
                if (title.Length == 0 && artist.Length == 0)
                    return new { active = false, selected = selectedSourceId, sessions = list.ToArray() };

                string key = app + "|" + title + "|" + artist + "|" + album;
                string art = await ReadArtworkAsync(props.Thumbnail, key);

                double pos = 0, dur = 0;
                try
                {
                    var tl = session.GetTimelineProperties();
                    if (tl != null && tl.EndTime > tl.StartTime)
                    {
                        dur = (tl.EndTime - tl.StartTime).TotalSeconds;
                        pos = Math.Max(0, (tl.Position - tl.StartTime).TotalSeconds);
                        if (dur > 0 && pos > dur) pos = dur;
                    }
                }
                catch { }

                return new
                {
                    active = true,
                    playing = status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    title,
                    artist,
                    album,
                    app,
                    appName = FriendlyAppName(app),
                    selected = selectedSourceId,
                    art,
                    position = Math.Round(pos, 1),
                    duration = Math.Round(dur, 1),
                    sessions = list.ToArray()
                };
            }
            catch
            {
                return new { active = false, selected = selectedSourceId, sessions = new object[0] };
            }
        }

        public static async Task<bool> ControlAsync(string cmd)
        {
            try
            {
                var mgr = await GetManagerAsync();
                var session = mgr != null ? PickSession(mgr, mgr.GetSessions()) : null;
                if (session != null)
                {
                    if (cmd == "toggle") return await AwaitOp(session.TryTogglePlayPauseAsync());
                    if (cmd == "next") return await AwaitOp(session.TrySkipNextAsync());
                    if (cmd == "prev") return await AwaitOp(session.TrySkipPreviousAsync());
                }
            }
            catch { }

            byte vk = 0;
            if (cmd == "toggle") vk = 0xB3;
            else if (cmd == "next") vk = 0xB0;
            else if (cmd == "prev") vk = 0xB1;
            if (vk == 0) return false;
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 2, UIntPtr.Zero);
            return true;
        }
    }
}
