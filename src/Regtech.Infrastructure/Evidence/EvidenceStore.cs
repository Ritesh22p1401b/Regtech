using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Regtech.Infrastructure.Evidence
{
    public sealed class StoredObject
    {
        public string Key { get; set; }
        public long SizeBytes { get; set; }
        public string Sha256 { get; set; }
    }

    /// <summary>Thrown when an upload exceeds the size limit while it is being written.</summary>
    public sealed class EvidenceTooLargeException : Exception
    {
        public EvidenceTooLargeException(long limit) : base("The file is larger than the " + (limit / 1024 / 1024) + " MB limit.") { }
    }

    /// <summary>
    /// Write-once storage for evidence originals. Implementations must keep content outside any web-served
    /// path, generate their own keys, and never modify an object once written.
    /// </summary>
    public interface IEvidenceStore
    {
        string Name { get; }

        /// <summary>Copies the stream to a new object, hashing as it goes; throws <see cref="EvidenceTooLargeException"/> past <paramref name="maxBytes"/>.</summary>
        StoredObject Save(Guid organisationId, Stream content, long maxBytes);

        Stream OpenRead(string key);

        /// <summary>A local file path for tools that need one (malware scanning), or null if the store is not file-based.</summary>
        string GetLocalPath(string key);

        /// <summary>Removes an object that was never recorded (an upload refused during validation).</summary>
        void DiscardUnrecorded(string key);
    }

    public sealed class LocalFileEvidenceStore : IEvidenceStore
    {
        private static readonly Regex KeyPattern = new Regex(@"^[0-9a-f]{32}/\d{4}/[0-9a-f]{32}\.bin$", RegexOptions.CultureInvariant);
        private readonly string _root;

        public LocalFileEvidenceStore(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("An evidence storage folder is required.", nameof(root));
            _root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        }

        public string Name => "LocalFile";

        public StoredObject Save(Guid organisationId, Stream content, long maxBytes)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            var key = organisationId.ToString("N") + "/" + DateTime.UtcNow.Year.ToString("0000") + "/" + Guid.NewGuid().ToString("N") + ".bin";
            var path = Resolve(key);
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            long total = 0;
            try
            {
                using (var sha = SHA256.Create())
                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = content.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        total += read;
                        if (total > maxBytes) throw new EvidenceTooLargeException(maxBytes);
                        output.Write(buffer, 0, read);
                        sha.TransformBlock(buffer, 0, read, null, 0);
                    }
                    sha.TransformFinalBlock(new byte[0], 0, 0);
                    output.Flush(true);
                    File.SetAttributes(path, FileAttributes.ReadOnly); // originals are never modified
                    return new StoredObject { Key = key, SizeBytes = total, Sha256 = Hex(sha.Hash) };
                }
            }
            catch
            {
                TryDelete(path);
                throw;
            }
        }

        public Stream OpenRead(string key) => new FileStream(Resolve(key), FileMode.Open, FileAccess.Read, FileShare.Read);

        public string GetLocalPath(string key) => Resolve(key);

        public void DiscardUnrecorded(string key) => TryDelete(Resolve(key));

        private string Resolve(string key)
        {
            if (key == null || !KeyPattern.IsMatch(key)) throw new ArgumentException("Invalid storage key.", nameof(key));
            var full = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Invalid storage key.", nameof(key));
            }
            return full;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static string Hex(byte[] hash)
        {
            var chars = new char[hash.Length * 2];
            for (var i = 0; i < hash.Length; i++)
            {
                chars[i * 2] = "0123456789abcdef"[hash[i] >> 4];
                chars[i * 2 + 1] = "0123456789abcdef"[hash[i] & 15];
            }
            return new string(chars);
        }

        /// <summary>Recomputes the SHA-256 of a stored object (download integrity check).</summary>
        public static string HashOf(Stream stream)
        {
            using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(stream));
        }
    }
}
