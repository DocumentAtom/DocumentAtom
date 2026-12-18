namespace DocumentAtom.Core.Archive
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;

    /// <summary>
    /// Read-only, in-memory access to a ZIP archive supplied by an untrusted source.
    /// Entries are never written to disk, so entry names cannot be used for path traversal, and the number of
    /// entries and the number of decompressed bytes are bounded.
    /// Instances are not thread safe.
    /// </summary>
    internal sealed class BoundedZipArchive : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Normalized entry names, using forward slashes, in archive order.
        /// </summary>
        public IReadOnlyList<string> EntryNames
        {
            get
            {
                return _Names;
            }
        }

        #endregion

        #region Private-Members

        private readonly Stream _Stream;
        private readonly ZipArchive _Archive;
        private readonly List<string> _Names = new List<string>();
        private readonly Dictionary<string, ZipArchiveEntry> _Entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        private readonly Dictionary<string, ZipArchiveEntry> _EntriesIgnoreCase = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly long _MaxBytes;
        private long _BytesRead = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Open an archive.  The stream is owned by this instance.
        /// </summary>
        /// <param name="stream">Seekable stream.</param>
        /// <param name="maxBytes">Maximum decompressed bytes that may be read, in total.  Zero for unlimited.</param>
        /// <param name="maxEntries">Maximum number of entries.  Zero for unlimited.</param>
        /// <exception cref="InvalidDataException">Thrown when the data is not a valid archive or has too many entries.</exception>
        public BoundedZipArchive(Stream stream, long maxBytes, int maxEntries)
        {
            ArgumentNullException.ThrowIfNull(stream);

            _Stream = stream;
            _MaxBytes = maxBytes;

            try
            {
                _Archive = new ZipArchive(stream, ZipArchiveMode.Read, true);

                if (maxEntries > 0 && _Archive.Entries.Count > maxEntries)
                    throw new InvalidDataException("The archive contains " + _Archive.Entries.Count + " entries, which exceeds the limit of " + maxEntries + ".");

                foreach (ZipArchiveEntry entry in _Archive.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/').TrimStart('/');
                    if (String.IsNullOrEmpty(name)) continue;

                    if (_Entries.TryAdd(name, entry)) _Names.Add(name);
                    _EntriesIgnoreCase.TryAdd(name, entry);
                }
            }
            catch (Exception)
            {
                _Archive?.Dispose();
                _Stream.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Open an archive file using the limits in the supplied settings.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <param name="settings">Processor settings.</param>
        /// <returns>Archive.</returns>
        public static BoundedZipArchive Open(string filename, ProcessorSettingsBase settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            if (String.IsNullOrEmpty(filename)) throw new ArgumentNullException(nameof(filename));

            return new BoundedZipArchive(
                new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.Read),
                settings.MaxArchiveBytes,
                settings.MaxArchiveEntries);
        }

        /// <summary>
        /// Verify that an archive file stays within the limits in the supplied settings, for use before handing the file to
        /// a library that decompresses it without limits.  .NET stops decompressing an entry at its declared size, so the
        /// sum of the declared sizes is an upper bound on what can be read.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <param name="settings">Processor settings.</param>
        /// <exception cref="InvalidDataException">Thrown when a limit is exceeded.</exception>
        public static void Validate(string filename, ProcessorSettingsBase settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            if (settings.MaxArchiveBytes == 0 && settings.MaxArchiveEntries == 0) return;
            if (!IsZipFile(filename)) return;

            using (BoundedZipArchive archive = Open(filename, settings))
            {
                archive.MeasureDeclaredBytes();
            }
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Dispose.
        /// </summary>
        public void Dispose()
        {
            _Archive.Dispose();
            _Stream.Dispose();
        }

        /// <summary>
        /// Determine whether an entry exists.
        /// </summary>
        /// <param name="name">Entry name.</param>
        /// <returns>True if the entry exists.</returns>
        public bool Contains(string name)
        {
            return Find(name) != null;
        }

        /// <summary>
        /// Determine whether any entry exists within a directory.
        /// </summary>
        /// <param name="directory">Directory name, without a trailing slash.</param>
        /// <returns>True if an entry exists.</returns>
        public bool ContainsDirectory(string directory)
        {
            return _Names.Any(n => n.StartsWith(directory + "/", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Get the sum of the decompressed sizes that the entries declare.
        /// </summary>
        /// <returns>Size in bytes.</returns>
        /// <exception cref="InvalidDataException">Thrown when the sum exceeds the limit.</exception>
        public long MeasureDeclaredBytes()
        {
            long total = 0;

            foreach (ZipArchiveEntry entry in _Archive.Entries)
            {
                if (entry.Length < 0 || entry.Length > Int64.MaxValue - total) throw LimitExceeded();
                total += entry.Length;
                if (_MaxBytes > 0 && total > _MaxBytes) throw LimitExceeded();
            }

            return total;
        }

        /// <summary>
        /// Read an entry.
        /// </summary>
        /// <param name="name">Entry name.</param>
        /// <returns>Entry data, or null if the entry does not exist.</returns>
        /// <exception cref="InvalidDataException">Thrown when the decompressed size limit is exceeded or the entry is corrupt.</exception>
        public byte[]? Read(string name)
        {
            ZipArchiveEntry? entry = Find(name);
            if (entry == null) return null;

            using (Stream source = entry.Open())
            using (MemoryStream target = new MemoryStream())
            {
                byte[] buffer = new byte[65536];
                int read;

                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    _BytesRead += read;
                    if (_MaxBytes > 0 && _BytesRead > _MaxBytes) throw LimitExceeded();
                    target.Write(buffer, 0, read);
                }

                return target.ToArray();
            }
        }

        #endregion

        #region Private-Methods

        private static bool IsZipFile(string filename)
        {
            using (FileStream fs = new FileStream(filename, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                return fs.ReadByte() == 0x50 && fs.ReadByte() == 0x4B;
            }
        }

        private ZipArchiveEntry? Find(string name)
        {
            if (String.IsNullOrEmpty(name)) return null;
            if (_Entries.TryGetValue(name, out ZipArchiveEntry? entry)) return entry;
            if (_EntriesIgnoreCase.TryGetValue(name, out entry)) return entry;
            return null;
        }

        private InvalidDataException LimitExceeded()
        {
            return new InvalidDataException("The decompressed size of the archive exceeds the limit of " + _MaxBytes + " bytes.");
        }

        #endregion
    }
}
