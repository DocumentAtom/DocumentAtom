namespace DocumentAtom.Documents.Epub
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Xml.Linq;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Archive;
    using DocumentAtom.Core.Helpers;

    /// <summary>
    /// Access to the parts of an EPUB file.
    /// </summary>
    internal sealed class EpubPackage : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Archive names of the content documents, in reading order.
        /// </summary>
        public List<string> ContentDocuments { get; } = new List<string>();

        /// <summary>
        /// Archive names of the raster images.
        /// </summary>
        public List<string> Images { get; } = new List<string>();

        /// <summary>
        /// Document metadata.
        /// </summary>
        public Dictionary<string, string> Metadata { get; } = new Dictionary<string, string>();

        #endregion

        #region Private-Members

        private readonly BoundedZipArchive _Archive;
        private readonly HashSet<string> _Encrypted = new HashSet<string>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Open a file.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <param name="settings">Processor settings, which supply the archive limits.</param>
        /// <exception cref="InvalidDataException">Thrown when the file is malformed.</exception>
        public EpubPackage(string filename, ProcessorSettingsBase settings)
        {
            _Archive = BoundedZipArchive.Open(filename, settings);

            try
            {
                ReadEncryption();
                ReadPackageDocument();
            }
            catch (Exception)
            {
                _Archive.Dispose();
                throw;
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
        }

        /// <summary>
        /// Read a content document.
        /// </summary>
        /// <param name="name">Archive name.</param>
        /// <returns>Text, or null if the file does not contain the document.</returns>
        /// <exception cref="InvalidDataException">Thrown when the document is encrypted.</exception>
        public string? ReadText(string name)
        {
            if (_Encrypted.Contains(name)) throw new InvalidDataException("The EPUB content is encrypted.");

            byte[]? data = _Archive.Read(name);
            if (data == null) return null;

            // EPUB content is UTF-8 or UTF-16, and UTF-16 requires a byte order mark
            using (StreamReader reader = new StreamReader(new MemoryStream(data), Encoding.UTF8, true))
            {
                return reader.ReadToEnd();
            }
        }

        /// <summary>
        /// Read an image.
        /// </summary>
        /// <param name="name">Archive name.</param>
        /// <returns>Data, or null if the image is missing, empty, or encrypted.</returns>
        public byte[]? ReadImage(string name)
        {
            if (_Encrypted.Contains(name)) return null;
            byte[]? data = _Archive.Read(name);
            return data == null || data.Length == 0 ? null : data;
        }

        #endregion

        #region Private-Methods

        private void ReadEncryption()
        {
            byte[]? data = _Archive.Read("META-INF/encryption.xml");
            if (data == null) return;

            // Files commonly obfuscate only their fonts, so record which entries are affected
            foreach (XElement reference in UntrustedXmlHelper.Parse(data, "META-INF/encryption.xml").Descendants().Where(e => e.Name.LocalName == "CipherReference"))
            {
                string? name = Resolve(String.Empty, reference.Attribute("URI")?.Value);
                if (name != null) _Encrypted.Add(name);
            }
        }

        private void ReadPackageDocument()
        {
            byte[]? container = _Archive.Read("META-INF/container.xml");
            if (container == null) throw new InvalidDataException("The file is not an EPUB file: META-INF/container.xml is missing.");

            string? path = UntrustedXmlHelper.Parse(container, "META-INF/container.xml")
                .Descendants().FirstOrDefault(e => e.Name.LocalName == "rootfile")?.Attribute("full-path")?.Value;

            path = Resolve(String.Empty, path);
            byte[]? package = path == null ? null : _Archive.Read(path);
            if (package == null) throw new InvalidDataException("The EPUB package document is missing.");

            int slash = path!.LastIndexOf('/');
            string directory = slash < 0 ? String.Empty : path.Substring(0, slash);
            XDocument document = UntrustedXmlHelper.Parse(package, path);

            ReadMetadata(document);

            Dictionary<string, string> manifest = new Dictionary<string, string>();

            foreach (XElement item in FindSection(document, "manifest"))
            {
                string? id = item.Attribute("id")?.Value;
                string? name = Resolve(directory, item.Attribute("href")?.Value);
                if (id == null || name == null) continue;

                manifest.TryAdd(id, name);

                string type = item.Attribute("media-type")?.Value ?? String.Empty;
                if (type.StartsWith("image/", StringComparison.OrdinalIgnoreCase) && type != "image/svg+xml") Images.Add(name);
            }

            foreach (XElement reference in FindSection(document, "spine"))
            {
                string? id = reference.Attribute("idref")?.Value;
                if (id != null && manifest.TryGetValue(id, out string? name)) ContentDocuments.Add(name);
            }

            if (ContentDocuments.Count == 0) throw new InvalidDataException("The EPUB package document does not list any content.");
        }

        private void ReadMetadata(XDocument document)
        {
            foreach (XElement element in FindSection(document, "metadata"))
            {
                string name = element.Name.LocalName;
                string value = element.Value.Trim();

                if (name == "meta")
                {
                    // EPUB 3 uses property attributes; EPUB 2 uses name and content attributes.  Refinements describe other elements.
                    if (element.Attribute("refines") != null) continue;
                    name = element.Attribute("property")?.Value ?? element.Attribute("name")?.Value ?? String.Empty;
                    if (value.Length == 0) value = element.Attribute("content")?.Value ?? String.Empty;
                }
                else if (name == "date")
                {
                    // EPUB 2 qualifies dates with an event, such as "modification"
                    string? qualifier = element.Attributes().FirstOrDefault(a => a.Name.LocalName == "event")?.Value;
                    if (!String.IsNullOrEmpty(qualifier)) name = "date:" + qualifier;
                }

                if (name.Length == 0 || value.Length == 0) continue;

                // Several creators, subjects, or identifiers can be listed
                if (!Metadata.TryAdd(name, value)) Metadata[name] += ", " + value;
            }
        }

        private static IEnumerable<XElement> FindSection(XDocument document, string name)
        {
            return document.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Elements() ?? Enumerable.Empty<XElement>();
        }

        private static string? Resolve(string directory, string? href)
        {
            if (String.IsNullOrWhiteSpace(href)) return null;

            int fragment = href.IndexOf('#');
            if (fragment >= 0) href = href.Substring(0, fragment);
            href = Uri.UnescapeDataString(href);

            // The result is only used to look up archive entries, so a path that climbs out of the archive finds nothing
            List<string> segments = new List<string>();
            string combined = href.StartsWith('/') ? href : directory + "/" + href;

            foreach (string segment in combined.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                if (segment == ".") continue;
                if (segment != "..") segments.Add(segment);
                else if (segments.Count > 0) segments.RemoveAt(segments.Count - 1);
                else return null;
            }

            return segments.Count > 0 ? String.Join('/', segments) : null;
        }

        #endregion
    }
}
