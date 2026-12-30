using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using Microsoft.Web.WebView2.Core;

namespace Chengyu
{
    // Serves the launcher inside its own WebView. No listening socket or HTTP server.
    internal static class MediaServer
    {
        const string Headers =
            "Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\n" +
            "Referrer-Policy: no-referrer\r\nCross-Origin-Resource-Policy: same-origin\r\n" +
            "Content-Security-Policy: default-src 'none'; script-src 'self'; " +
            "style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; " +
            "media-src 'self' blob: data:; font-src 'self' data:; connect-src 'self'; " +
            "frame-ancestors 'none'; form-action 'none'; base-uri 'none'\r\n";

        public static void Attach(CoreWebView2 core)
        {
            var environment = core.Environment;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All,
                CoreWebView2WebResourceRequestSourceKinds.All);
            core.WebResourceRequested += delegate(object sender, CoreWebView2WebResourceRequestedEventArgs e)
            {
                try
                {
                    var request = e.Request;
                    Uri url;
                    if (Uri.TryCreate(request.Uri, UriKind.Absolute, out url))
                    {
                        if (url.Scheme == "data" || url.Scheme == "blob") return;
                        if (url.Scheme == "https" && url.Host == "chengyu.local" &&
                            url.IsDefaultPort && url.UserInfo.Length == 0 &&
                            (request.Method == "GET" || request.Method == "HEAD"))
                        {
                            e.Response = Serve(environment, request, url);
                            return;
                        }
                    }
                    e.Response = environment.CreateWebResourceResponse(null, 403, "Forbidden", Headers);
                }
                catch (Exception)
                {
                    // Files may be renamed, removed, locked or disconnected between selections.
                    e.Response = Missing(environment);
                }
            };
        }

        static CoreWebView2WebResourceResponse Missing(CoreWebView2Environment environment)
        {
            return environment.CreateWebResourceResponse(null, 404, "Not Found", Headers);
        }

        static CoreWebView2WebResourceResponse Serve(CoreWebView2Environment environment,
            CoreWebView2WebResourceRequest request, Uri url)
        {
            bool head = request.Method == "HEAD";
            if (url.AbsolutePath != "/media")
            {
                string name = url.AbsolutePath == "/" ? "index.html" : Uri.UnescapeDataString(url.AbsolutePath.Substring(1));
                if (name.IndexOfAny(new[] { '/', '\\', '\0' }) >= 0) return Missing(environment);
                var asset = Assembly.GetExecutingAssembly().GetManifestResourceStream("web." + name);
                if (asset == null) return Missing(environment);
                string assetHeaders = Headers + "Content-Type: " + Mime(name) + "\r\nContent-Length: " + asset.Length + "\r\n";
                if (head) asset.Dispose();
                return environment.CreateWebResourceResponse(head ? null : asset, 200, "OK", assetHeaders);
            }

            if (!url.Query.StartsWith("?path=", StringComparison.Ordinal)) return Missing(environment);
            string path = Uri.UnescapeDataString(url.Query.Substring(6).Split('&')[0]);
            if (!Library.Media(path)) return Missing(environment);
            var file = new FileInfo(path);
            if (!file.Exists || !Library.Media(file.FullName)) return Missing(environment);
            long size = file.Length, start = 0, end = size - 1;
            bool partial = !head && request.Headers.Contains("Range");
            string headers = Headers + "Content-Type: " + Mime(path) + "\r\nAccept-Ranges: bytes\r\n";
            if (partial)
            {
                if (!TryRange(request.Headers.GetHeader("Range"), size, out start, out end))
                    return environment.CreateWebResourceResponse(null, 416, "Range Not Satisfiable",
                        headers + "Content-Range: bytes */" + size + "\r\nContent-Length: 0\r\n");
                headers += "Content-Range: bytes " + start + "-" + end + "/" + size + "\r\n";
            }
            long length = end - start + 1;
            headers += "Content-Length: " + length + "\r\n";
            Stream stream = head || length == 0 ? null : new FileSlice(file.FullName, start, length);
            return environment.CreateWebResourceResponse(stream, partial ? 206 : 200,
                partial ? "Partial Content" : "OK", headers);
        }

        // WebView2 requests a single range, which may be open-ended or relative to EOF.
        internal static bool TryRange(string header, long size, out long start, out long end)
        {
            start = 0;
            end = size - 1;
            if (size <= 0 || String.IsNullOrEmpty(header) ||
                !header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return false;
            string[] parts = header.Substring(6).Trim().Split('-');
            if (parts.Length != 2) return false;
            long n;
            if (parts[0].Length == 0)
            {
                if (!Int64.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out n) || n == 0) return false;
                start = Math.Max(0, size - n);
                return true;
            }
            if (!Int64.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out start) || start >= size) return false;
            if (parts[1].Length == 0) return true;
            if (!Int64.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out n) || n < start) return false;
            end = Math.Min(n, end);
            return true;
        }

        static string Mime(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": case ".mjs": return "text/javascript; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
                case ".woff2": return "font/woff2";
                case ".woff": return "font/woff";
                case ".ttf": return "font/ttf";
                case ".svg": return "image/svg+xml";
                case ".png": return "image/png";
                case ".jpg": case ".jpeg": case ".jfif": case "": return "image/jpeg";
                case ".ico": return "image/x-icon";
                case ".webp": return "image/webp";
                case ".avif": return "image/avif";
                case ".bmp": return "image/bmp";
                case ".gif": return "image/gif";
                case ".mp3": return "audio/mpeg";
                case ".wav": return "audio/wav";
                case ".m4a": return "audio/mp4";
                case ".flac": return "audio/flac";
                case ".aac": return "audio/aac";
                case ".ogg": case ".opus": return "audio/ogg";
                case ".mp4": case ".m4v": return "video/mp4";
                case ".webm": return "video/webm";
                default: return "application/octet-stream";
            }
        }

        // Expose precisely the requested bytes as a seekable COM-backed stream.
        // Release file handles at EOF even when WebView2 delays disposing the wrapper.
        internal sealed class FileSlice : Stream
        {
            readonly string path;
            readonly long start, length;
            long position;
            FileStream file;
            bool disposed;

            internal FileSlice(string path, long start, long length)
            {
                this.path = path;
                this.start = start;
                this.length = length;
                Open();
            }

            void Open()
            {
                file = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, 32768, FileOptions.SequentialScan);
                file.Position = start + position;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (disposed) throw new ObjectDisposedException("FileSlice");
                if (position >= length || count == 0) return 0;
                if (file == null) Open();
                int bytes = file.Read(buffer, offset, (int)Math.Min(count, length - position));
                position += bytes;
                if (position >= length || bytes == 0) CloseFile();
                return bytes;
            }

            void CloseFile()
            {
                if (file != null) file.Dispose();
                file = null;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) CloseFile();
                disposed = true;
                base.Dispose(disposing);
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                if (disposed) throw new ObjectDisposedException("FileSlice");
                long next = checked(offset + (origin == SeekOrigin.Begin ? 0 : origin == SeekOrigin.Current ? position : length));
                if (next < 0 || next > length) throw new IOException("Position outside media range.");
                if (file != null) file.Position = start + next;
                return position = next;
            }

            public override long Length { get { return length; } }
            public override long Position { get { return position; } set { Seek(value, SeekOrigin.Begin); } }
            public override bool CanRead { get { return !disposed; } }
            public override bool CanSeek { get { return !disposed; } }
            public override bool CanWrite { get { return false; } }
            public override void Flush() { }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }
}
