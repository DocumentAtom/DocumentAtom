namespace DocumentAtom.Documents.Helpers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Xml.Linq;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Archive;
    using DocumentAtom.Core.Helpers;

    /// <summary>
    /// Reads the core properties of Office Open XML documents.
    /// </summary>
    internal static class OfficeMetadataReader
    {
        #region Public-Methods

        /// <summary>
        /// Read the core properties.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <param name="settings">Processor settings, which supply the archive limits.</param>
        /// <returns>Property names and values.  Empty if the document has no core properties.</returns>
        public static Dictionary<string, string> Read(string filename, ProcessorSettingsBase settings)
        {
            return ReadPart(filename, settings, "/core-properties", "docProps/core.xml");
        }

        /// <summary>
        /// Read the name of the application that created the document.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <param name="settings">Processor settings, which supply the archive limits.</param>
        /// <returns>Application name, or null if not stated.</returns>
        public static string? ReadApplication(string filename, ProcessorSettingsBase settings)
        {
            ReadPart(filename, settings, "/extended-properties", "docProps/app.xml").TryGetValue("Application", out string? application);
            return application;
        }

        #endregion

        #region Private-Methods

        private static Dictionary<string, string> ReadPart(string filename, ProcessorSettingsBase settings, string relationship, string defaultPart)
        {
            if (String.IsNullOrEmpty(filename)) throw new ArgumentNullException(nameof(filename));
            Dictionary<string, string> ret = new Dictionary<string, string>();

            using (BoundedZipArchive archive = BoundedZipArchive.Open(filename, settings))
            {
                string part = FindPart(archive, relationship) ?? defaultPart;
                byte[]? data = archive.Read(part);
                if (data == null) return ret;

                foreach (XElement element in UntrustedXmlHelper.Parse(data, part).Root?.Elements() ?? Enumerable.Empty<XElement>())
                {
                    ret.TryAdd(element.Name.LocalName, element.Value);
                }
            }

            return ret;
        }

        private static string? FindPart(BoundedZipArchive archive, string relationship)
        {
            // Office uses fixed locations, but other software can store the properties anywhere in the package
            byte[]? data = archive.Read("_rels/.rels");
            if (data == null) return null;

            return UntrustedXmlHelper.Parse(data, "_rels/.rels").Root?.Elements()
                .FirstOrDefault(e => e.Attribute("Type")?.Value.EndsWith(relationship, StringComparison.Ordinal) == true)
                ?.Attribute("Target")?.Value.TrimStart('/');
        }

        #endregion
    }
}
