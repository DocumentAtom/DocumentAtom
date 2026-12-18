namespace DocumentAtom.Documents.Email
{
    using System;
    using System.IO;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Archive;
    using DocumentAtom.Core.TypeDetection;
    using DocumentAtom.Documents.Epub;
    using DocumentAtom.Documents.Excel;
    using DocumentAtom.Documents.Image;
    using DocumentAtom.Documents.OpenDocument;
    using DocumentAtom.Documents.Pdf;
    using DocumentAtom.Documents.PowerPoint;
    using DocumentAtom.Documents.RichText;
    using DocumentAtom.Documents.Word;
    using DocumentAtom.Text;
    using DocumentAtom.Text.Csv;
    using DocumentAtom.Text.Html;
    using DocumentAtom.Text.Json;
    using DocumentAtom.Text.Markdown;
    using DocumentAtom.Text.Xml;

    /// <summary>
    /// Selects the processor for an email attachment.
    /// </summary>
    internal sealed class AttachmentProcessorFactory
    {
        #region Private-Members

        private readonly EmailProcessorSettings _Settings;
        private readonly ImageProcessorSettings? _ImageSettings;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Email processor settings.</param>
        /// <param name="imageSettings">Image processor settings, if text is to be extracted from images.</param>
        public AttachmentProcessorFactory(EmailProcessorSettings settings, ImageProcessorSettings? imageSettings)
        {
            _Settings = settings;
            _ImageSettings = imageSettings;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Determine whether an attachment is itself an email message.
        /// </summary>
        /// <param name="attachment">Attachment.</param>
        /// <param name="data">Attachment data.</param>
        /// <returns>True if the attachment is a message.</returns>
        public bool IsMessage(EmailAttachment attachment, byte[] data)
        {
            DocumentTypeEnum type = Detect(attachment, data);
            return type == DocumentTypeEnum.Eml || type == DocumentTypeEnum.Msg;
        }

        /// <summary>
        /// Create a processor.
        /// </summary>
        /// <param name="attachment">Attachment.</param>
        /// <param name="data">Attachment data.</param>
        /// <param name="budget">Budget, from which the decompressed size of archive-based attachments is deducted.</param>
        /// <returns>Processor.</returns>
        /// <exception cref="NotSupportedException">Thrown when the format is not supported.</exception>
        public ProcessorBase Create(EmailAttachment attachment, byte[] data, AttachmentBudget budget)
        {
            DocumentTypeEnum type = Detect(attachment, data);
            bool hierarchy = _Settings.BuildHierarchy;

            switch (type)
            {
                case DocumentTypeEnum.Csv:
                    return new CsvProcessor(new CsvProcessorSettings());
                case DocumentTypeEnum.Tsv:
                    return new CsvProcessor(new CsvProcessorSettings { ColumnDelimiter = '\t' });
                case DocumentTypeEnum.Docx:
                    return new DocxProcessor(Limit(new DocxProcessorSettings { BuildHierarchy = hierarchy }, data, budget), _ImageSettings!);
                case DocumentTypeEnum.Epub:
                    return new EpubProcessor(Limit(new EpubProcessorSettings { BuildHierarchy = hierarchy }, data, budget), _ImageSettings);
                case DocumentTypeEnum.Html:
                    return new HtmlProcessor(new HtmlProcessorSettings { BuildHierarchy = hierarchy });
                case DocumentTypeEnum.Json:
                    return new JsonProcessor(new JsonProcessorSettings { BuildHierarchy = hierarchy });
                case DocumentTypeEnum.Markdown:
                    return new MarkdownProcessor(new MarkdownProcessorSettings { BuildHierarchy = hierarchy });
                case DocumentTypeEnum.Odp:
                    return new OdpProcessor(Limit(new OdpProcessorSettings { BuildHierarchy = hierarchy }, data, budget), _ImageSettings);
                case DocumentTypeEnum.Ods:
                    return new OdsProcessor(Limit(new OdsProcessorSettings { BuildHierarchy = hierarchy }, data, budget), _ImageSettings);
                case DocumentTypeEnum.Odt:
                    return new OdtProcessor(Limit(new OdtProcessorSettings { BuildHierarchy = hierarchy }, data, budget), _ImageSettings);
                case DocumentTypeEnum.Pdf:
                    return new PdfProcessor(new PdfProcessorSettings(), _ImageSettings!);
                case DocumentTypeEnum.Png:
                    if (_ImageSettings == null) throw new NotSupportedException("image text extraction is not enabled");
                    return new ImageProcessor(_ImageSettings);
                case DocumentTypeEnum.Pptx:
                    return new PptxProcessor(Limit(new PptxProcessorSettings { BuildHierarchy = hierarchy }, data, budget), _ImageSettings!);
                case DocumentTypeEnum.Rtf:
                    return new RtfProcessor(new RtfProcessorSettings(), _ImageSettings!);
                case DocumentTypeEnum.Text:
                    return new TextProcessor(new TextProcessorSettings());
                case DocumentTypeEnum.Xlsx:
                    return new XlsxProcessor(Limit(new XlsxProcessorSettings { BuildHierarchy = hierarchy }, data, budget), _ImageSettings!);
                case DocumentTypeEnum.Gpx:
                case DocumentTypeEnum.Svg:
                case DocumentTypeEnum.Xml:
                    return new XmlProcessor(new XmlProcessorSettings { BuildHierarchy = hierarchy });
                default:
                    throw new NotSupportedException("the format is not supported (" + (attachment.ContentType ?? type.ToString()) + ")");
            }
        }

        #endregion

        #region Private-Methods

        private static DocumentTypeEnum Detect(EmailAttachment attachment, byte[] data)
        {
            string extension = Path.GetExtension(attachment.Name).ToLowerInvariant();

            // Mail clients often send delimited text and Markdown with a generic content type
            string? contentType = attachment.ContentType;
            if (extension == ".csv") contentType = "text/csv";
            else if (extension == ".tsv") contentType = "text/tab-separated-values";
            else if (extension == ".md" || extension == ".markdown") contentType = "text/markdown";

            using (TypeDetector detector = new TypeDetector(Path.GetTempPath()))
            {
                DocumentTypeEnum type = detector.Process(data, contentType!).Type;

                // HTML is recognized by its document type declaration, which mail clients often omit
                bool html = extension == ".html" || extension == ".htm"
                    || (contentType != null && contentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase));
                if (type == DocumentTypeEnum.Text && html) return DocumentTypeEnum.Html;
                if (type != DocumentTypeEnum.Unknown) return type;
            }

            // Some generators omit the optional parts by which Office documents are recognized
            if (data.Length > 1 && data[0] == 'P' && data[1] == 'K')
            {
                if (extension == ".docx") return DocumentTypeEnum.Docx;
                if (extension == ".xlsx") return DocumentTypeEnum.Xlsx;
                if (extension == ".pptx") return DocumentTypeEnum.Pptx;
            }

            return DocumentTypeEnum.Unknown;
        }

        private T Limit<T>(T settings, byte[] data, AttachmentBudget budget) where T : ProcessorSettingsBase
        {
            settings.MaxArchiveEntries = _Settings.MaxArchiveEntries;
            settings.MaxArchiveBytes = 0;
            if (budget.UnlimitedArchiveBytes) return settings;
            if (budget.ArchiveBytes < 1) throw new InvalidDataException("the decompressed size limit of " + _Settings.MaxArchiveBytes + " bytes was reached");

            settings.MaxArchiveBytes = budget.ArchiveBytes;
            using (BoundedZipArchive archive = new BoundedZipArchive(new MemoryStream(data, false), settings.MaxArchiveBytes, settings.MaxArchiveEntries))
            {
                budget.ArchiveBytes -= archive.MeasureDeclaredBytes();
            }

            return settings;
        }

        #endregion
    }
}
