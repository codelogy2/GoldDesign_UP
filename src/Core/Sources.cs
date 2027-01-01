using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
namespace GoldDesign.Core
{
    public interface ISource : IDisposable { Stream Open(string relative); Stream OpenAt(string relative, ref long offset); ISource Pin(string commit); }
    public sealed class GitHubSource : ISource
    {
        readonly string baseUrl, reference;
        public GitHubSource(string baseUrl, string reference)
        {
            if (!baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("HTTPS required");
            this.baseUrl = baseUrl.TrimEnd('/'); this.reference = reference;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }
        public string UrlOf(string relative)
        {
            return baseUrl + "/" + reference + "/" + string.Join("/", Paths.Normalize(relative).Split('/').Select(Uri.EscapeDataString).ToArray());
        }
        public ISource Pin(string commit) { return new GitHubSource(baseUrl, commit); }
        public Stream Open(string relative) { long zero = 0; return OpenAt(relative, ref zero); }
        public Stream OpenAt(string relative, ref long offset)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    var request = (HttpWebRequest)WebRequest.Create(UrlOf(relative));
                    request.UserAgent = "GoldDesign-Updater";
                    request.Timeout = 15000; request.ReadWriteTimeout = 30000;
                    if (offset > 0) request.AddRange(offset);
                    var response = (HttpWebResponse)request.GetResponse();
                    if (response.StatusCode != HttpStatusCode.PartialContent) offset = 0;
                    return response.GetResponseStream();
                }
                catch (WebException) { if (attempt == 3) throw; System.Threading.Thread.Sleep(500 * attempt); }
            }
        }
        public void Dispose() { }
    }
    public sealed class ZipSource : ISource
    {
        readonly ZipArchive zip;
        public ZipSource(string file) { zip = new ZipArchive(File.OpenRead(file), ZipArchiveMode.Read); }
        public ISource Pin(string commit) { return this; }
        public Stream OpenAt(string relative, ref long offset) { offset = 0; return Open(relative); }
        public Stream Open(string relative)
        {
            var name = Paths.Normalize(relative);
            var found = zip.Entries.Where(e => e.FullName.Replace('\\', '/') == name).ToList();
            if (found.Count != 1) throw new FileNotFoundException("Missing or duplicate ZIP entry: " + name);
            return found[0].Open();
        }
        public void Dispose() { zip.Dispose(); }
    }
}
