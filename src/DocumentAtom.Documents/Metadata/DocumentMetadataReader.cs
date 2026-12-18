namespace DocumentAtom.Documents.Metadata
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Metadata;
    using DocumentAtom.Core.TypeDetection;
    using DocumentAtom.Documents.Email;
    using DocumentAtom.Documents.Epub;
    using DocumentAtom.Documents.Excel;
    using DocumentAtom.Documents.Helpers;
    using DocumentAtom.Documents.OpenDocument;
    using DocumentAtom.Documents.Pdf;
    using DocumentAtom.Documents.PowerPoint;
    using DocumentAtom.Documents.RichText;
    using DocumentAtom.Documents.Word;

    /// <summary>
    /// Reads document-level metadata, such as title, author, and dates, after detecting the document type.
    /// Supports DOCX, XLSX, PPTX, PDF, RTF, ODT, ODS, ODP, EPUB, EML, and MSG.
    /// Methods are thread safe.
    /// </summary>
    public static class DocumentMetadataReader
    {
        #region Public-Methods

        /// <summary>
        /// Read metadata from a byte array.
        /// </summary>
        /// <param name="data">Document data.</param>
        /// <returns>Metadata.  For types that are not supported, only the type is populated.  Never null.</returns>
        /// <exception cref="ArgumentNullException">Thrown when data is null or empty.</exception>
        /// <exception cref="InvalidDataException">Thrown when the document is malformed.</exception>
        public static DocumentMetadata Read(byte[] data)
        {
            if (data == null || data.Length < 1) throw new ArgumentNullException(nameof(data));

            string filename = Path.Combine(Path.GetTempPath(), "documentatom-" + Guid.NewGuid().ToString());

            try
            {
                File.WriteAllBytes(filename, data);
                return Read(filename);
            }
            finally
            {
                File.Delete(filename);
            }
        }

        /// <summary>
        /// Read metadata from a file.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <returns>Metadata.  For types that are not supported, only the type is populated.  Never null.</returns>
        /// <exception cref="ArgumentNullException">Thrown when filename is null or empty.</exception>
        /// <exception cref="InvalidDataException">Thrown when the document is malformed.</exception>
        public static DocumentMetadata Read(string filename)
        {
            if (String.IsNullOrEmpty(filename)) throw new ArgumentNullException(nameof(filename));

            DocumentMetadata ret = new DocumentMetadata();
            using (TypeDetector detector = new TypeDetector(Path.GetTempPath()))
            {
                ret.Type = detector.Process(filename);
            }

            switch (ret.Type.Type)
            {
                case DocumentTypeEnum.Docx:
                    using (DocxProcessor processor = new DocxProcessor()) ReadOffice(ret, filename, processor.GetMetadata(filename), processor.Settings);
                    break;
                case DocumentTypeEnum.Xlsx:
                    using (XlsxProcessor processor = new XlsxProcessor()) ReadOffice(ret, filename, processor.GetMetadata(filename), processor.Settings);
                    break;
                case DocumentTypeEnum.Pptx:
                    using (PptxProcessor processor = new PptxProcessor()) ReadOffice(ret, filename, processor.GetMetadata(filename), processor.Settings);
                    break;
                case DocumentTypeEnum.Pdf:
                    using (PdfProcessor processor = new PdfProcessor()) ReadPdf(ret, processor.GetMetadata(filename));
                    break;
                case DocumentTypeEnum.Rtf:
                    using (RtfProcessor processor = new RtfProcessor()) ReadRtf(ret, processor.GetMetadata(filename));
                    break;
                case DocumentTypeEnum.Odt:
                    using (OdtProcessor processor = new OdtProcessor()) ReadOpenDocument(ret, processor.GetMetadata(filename));
                    break;
                case DocumentTypeEnum.Ods:
                    using (OdsProcessor processor = new OdsProcessor()) ReadOpenDocument(ret, processor.GetMetadata(filename));
                    break;
                case DocumentTypeEnum.Odp:
                    using (OdpProcessor processor = new OdpProcessor()) ReadOpenDocument(ret, processor.GetMetadata(filename));
                    break;
                case DocumentTypeEnum.Epub:
                    using (EpubProcessor processor = new EpubProcessor()) ReadEpub(ret, processor.GetMetadata(filename));
                    break;
                case DocumentTypeEnum.Eml:
                case DocumentTypeEnum.Msg:
                    using (EmailProcessor processor = new EmailProcessor()) ReadEmail(ret, processor.GetMetadata(filename));
                    break;
            }

            return ret;
        }

        #endregion

        #region Private-Methods

        private static void ReadOffice(DocumentMetadata metadata, string filename, Dictionary<string, string> properties, ProcessorSettingsBase settings)
        {
            metadata.Properties = properties;
            metadata.Title = Get(properties, "title");
            metadata.Author = Get(properties, "creator");
            metadata.LastModifiedBy = Get(properties, "lastModifiedBy");
            metadata.Subject = Get(properties, "subject");
            metadata.Description = Get(properties, "description");
            metadata.Keywords = Get(properties, "keywords");
            metadata.Language = Get(properties, "language");
            metadata.Created = DocumentDate.Parse(Get(properties, "created"));
            metadata.Modified = DocumentDate.Parse(Get(properties, "modified"));
            metadata.Application = OfficeMetadataReader.ReadApplication(filename, settings);
        }

        private static void ReadPdf(DocumentMetadata metadata, Dictionary<string, string> properties)
        {
            metadata.Properties = properties;
            metadata.Title = Get(properties, "Title");
            metadata.Author = Get(properties, "Author");
            metadata.Subject = Get(properties, "Subject");
            metadata.Keywords = Get(properties, "Keywords");
            metadata.Application = Get(properties, "Creator") ?? Get(properties, "Producer");
            metadata.Created = DocumentDate.Parse(Get(properties, "CreationDate"));
            metadata.Modified = DocumentDate.Parse(Get(properties, "ModifiedDate"));
        }

        private static void ReadRtf(DocumentMetadata metadata, Dictionary<string, string> properties)
        {
            metadata.Properties = properties;
            metadata.Title = Get(properties, "title");
            metadata.Author = Get(properties, "author");
            metadata.LastModifiedBy = Get(properties, "operator");
            metadata.Subject = Get(properties, "subject");
            metadata.Description = Get(properties, "comments");
            metadata.Keywords = Get(properties, "keywords");
            metadata.Created = DocumentDate.Parse(Get(properties, "createTime"));
            metadata.Modified = DocumentDate.Parse(Get(properties, "revisionTime"));
        }

        private static void ReadOpenDocument(DocumentMetadata metadata, Dictionary<string, string> properties)
        {
            // In OpenDocument files, creator is the person that last modified the document
            metadata.Properties = properties;
            metadata.Title = Get(properties, "title");
            metadata.Author = Get(properties, "initial-creator") ?? Get(properties, "creator");
            metadata.LastModifiedBy = Get(properties, "creator");
            metadata.Subject = Get(properties, "subject");
            metadata.Description = Get(properties, "description");
            metadata.Keywords = Get(properties, "keyword");
            metadata.Language = Get(properties, "language");
            metadata.Application = Get(properties, "generator");
            metadata.Created = DocumentDate.Parse(Get(properties, "creation-date"));
            metadata.Modified = DocumentDate.Parse(Get(properties, "date"));
        }

        private static void ReadEpub(DocumentMetadata metadata, Dictionary<string, string> properties)
        {
            metadata.Properties = properties;
            metadata.Title = Get(properties, "title");
            metadata.Author = Get(properties, "creator");
            metadata.Subject = Get(properties, "subject");
            metadata.Description = Get(properties, "description");
            metadata.Language = Get(properties, "language");
            metadata.Created = DocumentDate.Parse(Get(properties, "date") ?? Get(properties, "date:creation") ?? Get(properties, "date:publication"));
            metadata.Modified = DocumentDate.Parse(Get(properties, "dcterms:modified") ?? Get(properties, "date:modification"));
        }

        private static void ReadEmail(DocumentMetadata metadata, Dictionary<string, string> properties)
        {
            metadata.Properties = properties;
            metadata.Title = Get(properties, "Subject");
            metadata.Subject = Get(properties, "Subject");
            metadata.Author = Get(properties, "From");
            metadata.Created = DocumentDate.Parse(Get(properties, "Date"));
        }

        private static string? Get(Dictionary<string, string> properties, string name)
        {
            return properties.TryGetValue(name, out string? value) && !String.IsNullOrWhiteSpace(value) ? value : null;
        }

        #endregion
    }
}
