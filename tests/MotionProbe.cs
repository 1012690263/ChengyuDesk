using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Chengyu
{
    // Compiled into the test executable only. Neither the normal entry point
    // nor the user's persistent WebView profile is used during a recording.
    internal static class MotionProbe
    {
        internal static string Root = Application.StartupPath;
        internal static string Mode, Sequence, DirectoryName, Format;
        internal static int Width, Height, Delay;
        internal static int[] Frames;
        internal static bool Passed;
        internal static void Log(string message)
        {
            File.AppendAllText(Path.Combine(Root, "capture.log"), message + Environment.NewLine);
        }

        [STAThread]
        static int Main()
        {
            File.WriteAllText(Path.Combine(Root, "capture.log"), "");
            try
            {
                var args = File.ReadAllLines(Path.Combine(Root, "capture.args"));
                Mode = args[0];
                Sequence = File.ReadAllText(args[1]);
                DirectoryName = Path.Combine(Root, args[2]);
                Format = args[3];
                Width = int.Parse(args[4]);
                Height = int.Parse(args[5]);
                Delay = int.Parse(args[6]);
                Frames = args.Skip(7).Select(int.Parse).ToArray();
                Directory.CreateDirectory(DirectoryName);
                Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", Path.Combine(Root,".Motion","WebView"));
                Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS",
                    "--disable-backgrounding-occluded-windows --disable-renderer-backgrounding " +
                    "--disable-background-timer-throttling --disable-features=CalculateNativeWinOcclusion");
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var window = new Desk(true)) Application.Run(window);
                if (!Passed) {
                    string failure = Path.Combine(Root,"failure.txt");
                    if (File.Exists(failure)) Log(File.ReadAllText(failure));
                }
                return Passed ? 0 : 1;
            }
            catch (Exception ex) { Log(ex.ToString()); return 1; }
        }
    }

    internal partial class Desk
    {
        static Desk() { ProfileSuffix = ".Motion"; }
        internal Desk(bool capture) : this()
        {
            profile = Path.Combine(MotionProbe.Root, ProfileSuffix);
            Opacity = 0;
            ShowInTaskbar = false;
            MinimumSize = Size.Empty;
            ClientSize = new Size(MotionProbe.Width, MotionProbe.Height);
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        async Task RunMotion(string script)
        {
            string result = await view.CoreWebView2.ExecuteScriptAsync(
                "try {\n" + script + "\n;true } catch(e) { String(e.stack || e) }");
            if (result != "true") throw new InvalidOperationException("Sequence error: " + result);
        }

        async partial void OnReady()
        {
            try
            {
                var core = view.CoreWebView2;
                ClientSize = new Size(MotionProbe.Width, MotionProbe.Height);
                double scale = Double.Parse(await core.ExecuteScriptAsync("devicePixelRatio"), CultureInfo.InvariantCulture);
                if (Math.Abs(scale - 1) > .001) view.ZoomFactor /= scale;
                var timeout = Stopwatch.StartNew();
                int stable = 0;
                while (stable < 3)
                {
                    await Task.Delay(140);
                    string ready = await core.ExecuteScriptAsync(@"document.documentElement.dataset.ready === '1' &&
                        document.fonts.status === 'loaded' && pending.size === 0 &&
                        [...document.querySelectorAll('#desktop img.iconPic')].every(i=>{
                           const r = i.getBoundingClientRect();
                           return r.bottom<=0 || r.top>=innerHeight || r.right<=0 || r.left>=innerWidth || i.naturalWidth>0;
                        })");
                    stable = ready == "true" ? stable + 1 : 0;
                    if (timeout.ElapsedMilliseconds > 18000)
                    {
                        if (await core.ExecuteScriptAsync("document.documentElement.dataset.ready==='1'") != "true")
                            throw new TimeoutException("Desktop did not become ready.");
                        MotionProbe.Log("Icon settling timeout. Continuing with available icons.");
                        break;
                    }
                }
                await Task.Delay(300);
                MotionProbe.Log("Viewport, device scale, loaded icons, pending: " +
                    await core.ExecuteScriptAsync("[innerWidth,innerHeight,devicePixelRatio,[...document.querySelectorAll('img.iconPic')].filter(i=>i.naturalWidth).length,pending.size]"));
                await RunMotion("window.motionMode = " + json.Serialize(MotionProbe.Mode) + ";\n" +
                    MotionProbe.Sequence + "\n;if(typeof window.motionStep !== 'function') throw Error('Missing window.motionStep');");
                await Task.Delay(180);
                var format = MotionProbe.Format == "jpg" ? CoreWebView2CapturePreviewImageFormat.Jpeg : CoreWebView2CapturePreviewImageFormat.Png;
                int count = 0;
                var timer = Stopwatch.StartNew();
                using (var index = File.CreateText(Path.Combine(MotionProbe.DirectoryName, "frames.txt")))
                {
                    foreach (int frame in MotionProbe.Frames)
                    {
                        await RunMotion("window.motionFrame=" + frame + ";window.motionStep(window.motionFrame*1000/30);");
                        if (MotionProbe.Delay > 0) await Task.Delay(MotionProbe.Delay);
                        string name = frame.ToString("D6", CultureInfo.InvariantCulture) + "." + MotionProbe.Format;
                        string path = Path.Combine(MotionProbe.DirectoryName,name);
                        using (var file = File.Create(path)) await core.CapturePreviewAsync(format, file);
                        if (count++ == 0)
                        {
                            using (var image = Image.FromFile(path))
                            {
                                MotionProbe.Log("Rendered " + image.Width + "x" + image.Height);
                                if (image.Width != MotionProbe.Width || image.Height != MotionProbe.Height)
                                    throw new Exception("Unexpected preview size.");
                            }
                        }
                        index.WriteLine(name);
                        if (count % 30 == 0 || count == MotionProbe.Frames.Length)
                        {
                            index.Flush();
                            MotionProbe.Log(String.Format(CultureInfo.InvariantCulture, "{0}/{1} frames, {2:F1} ms/frame",
                                count,MotionProbe.Frames.Length,timer.Elapsed.TotalMilliseconds / count));
                        }
                    }
                }
                MotionProbe.Passed = true;
            }
            catch(Exception ex) { MotionProbe.Log(ex.ToString()); }
            finally { Close(); }
        }
    }
}
