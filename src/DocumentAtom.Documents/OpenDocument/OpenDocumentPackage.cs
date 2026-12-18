namespace DocumentAtom.Documents.OpenDocument
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Xml.Linq;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Archive;
    using DocumentAtom.Core.Helpers;

    /// <summary>
    /// Access to the parts of an OpenDocument file.
    /// </summary>
    internal sealed class OpenDocumentPackage : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Number of table cells read so far.
        /// </summary>
        public long CellsRead { get; set; } = 0;

        #endregion

        #region Private-Members

        private readonly BoundedZipArchive _Archive;
        private readonly Dictionary<string, bool> _OrderedListStyles = new Dictionary<string, bool>();
        private readonly Dictionary<string, string> _ParentStyles = new Dictionary<string, string>();

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Open a file.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <param name="settings">Processor settings, which supply the archive limits.</param>
        public OpenDocumentPackage(string filename, ProcessorSettingsBase settings)
        {
            _Archive = BoundedZipArchive.Open(filename, settings);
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
        /// Read the body of the document.
        /// </summary>
        /// <param name="kind">Name of the body element: text, spreadsheet, or presentation.</param>
        /// <returns>Body element.</returns>
        /// <exception cref="InvalidDataException">Thrown when the file is encrypted, malformed, or a different kind of document.</exception>
        public XElement ReadBody(string kind)
        {
            if (IsEncrypted()) throw new InvalidDataException("The document is password protected.");

            byte[]? data = _Archive.Read("content.xml");
            if (data == null) throw new InvalidDataException("The file is not an OpenDocument file: content.xml is missing.");

            XElement? root = UntrustedXmlHelper.Parse(data, "content.xml").Root;
            XElement? body = root?.Element(OpenDocumentNames.Office + "body")?.Element(OpenDocumentNames.Office + kind);
            if (root == null || body == null) throw new InvalidDataException("The file is not an OpenDocument " + kind + " document.");

            ReadStyles(root);

            byte[]? styles = _Archive.Read("styles.xml");
            if (styles != null) ReadStyles(UntrustedXmlHelper.Parse(styles, "styles.xml").Root);

            return body;
        }

        /// <summary>
        /// Read document metadata.
        /// </summary>
        /// <returns>Property names and values.</returns>
        public Dictionary<string, string> ReadMetadata()
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            byte[]? data = _Archive.Read("meta.xml");
            if (data == null) return ret;

            XElement? meta = UntrustedXmlHelper.Parse(data, "meta.xml").Root?.Element(OpenDocumentNames.Office + "meta");
            if (meta == null) return ret;

            foreach (XElement element in meta.Elements())
            {
                string name = element.Name.LocalName;
                if (name == "user-defined") name = element.Attribute(OpenDocumentNames.Meta + "name")?.Value ?? name;
                if (String.IsNullOrWhiteSpace(element.Value)) continue;

                // Keywords can be stored one per element
                if (!ret.TryAdd(name, element.Value) && name == "keyword") ret[name] += ", " + element.Value;
            }

            return ret;
        }

        /// <summary>
        /// Read a picture.
        /// </summary>
        /// <param name="href">Reference from the document.</param>
        /// <returns>Data, or null if the picture is not stored in the file.</returns>
        public byte[]? ReadPicture(string? href)
        {
            if (String.IsNullOrEmpty(href)) return null;
            if (href.StartsWith("./", StringComparison.Ordinal)) href = href.Substring(2);

            // Anything that is not an entry in this archive, including URLs and paths outside it, is not found
            byte[]? data = _Archive.Read(href) ?? _Archive.Read(Uri.UnescapeDataString(href));
            return data == null || data.Length == 0 ? null : data;
        }

        /// <summary>
        /// Determine whether a list style numbers its items.
        /// </summary>
        /// <param name="style">List style name.</param>
        /// <returns>True if the list is ordered.</returns>
        public bool IsOrderedListStyle(string? style)
        {
            return style != null && _OrderedListStyles.TryGetValue(style, out bool ordered) && ordered;
        }

        /// <summary>
        /// Get the heading level implied by a paragraph style.
        /// </summary>
        /// <param name="style">Paragraph style name.</param>
        /// <returns>1 for titles, 2 for subtitles, otherwise null.</returns>
        public int? GetStyleHeadingLevel(string? style)
        {
            if (style == null) return null;

            // Direct formatting produces an automatic style that inherits from the named style
            if (style != "Title" && style != "Subtitle") _ParentStyles.TryGetValue(style, out style);
            if (style == "Title") return 1;
            if (style == "Subtitle") return 2;
            return null;
        }

        #endregion

        #region Private-Methods

        private bool IsEncrypted()
        {
            // LibreOffice can store the whole document as a single encrypted entry
            if (_Archive.Contains("encrypted-package")) return true;

            byte[]? data = _Archive.Read("META-INF/manifest.xml");
            if (data == null) return false;

            return UntrustedXmlHelper.Parse(data, "META-INF/manifest.xml").Descendants().Any(e =>
                e.Name.LocalName == "encryption-data"
                && e.Parent!.Attributes().Any(a => a.Name.LocalName == "full-path" && a.Value == "content.xml"));
        }

        private void ReadStyles(XElement? root)
        {
            if (root == null) return;

            foreach (XElement style in root.Descendants(OpenDocumentNames.Text + "list-style"))
            {
                string? name = style.Attribute(OpenDocumentNames.Style + "name")?.Value;
                XElement? level = style.Elements().FirstOrDefault();
                if (name != null && level != null) _OrderedListStyles.TryAdd(name, level.Name.LocalName == "list-level-style-number");
            }

            foreach (XElement style in root.Descendants(OpenDocumentNames.Style + "style"))
            {
                string? name = style.Attribute(OpenDocumentNames.Style + "name")?.Value;
                string? parent = style.Attribute(OpenDocumentNames.Style + "parent-style-name")?.Value;
                string? family = style.Attribute(OpenDocumentNames.Style + "family")?.Value;
                if (name != null && parent != null && family == "paragraph") _ParentStyles.TryAdd(name, parent);
            }
        }

        #endregion
    }
}
