namespace DocumentAtom.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Api;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Chunking;
    using DocumentAtom.Documents.Email;
    using DocumentAtom.Documents.Epub;
    using DocumentAtom.Documents.Excel;
    using DocumentAtom.Documents.Image;
    using DocumentAtom.Documents.Ocr;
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
    using WatsonWebserver.Core;

    internal sealed class AtomRequestProcessor
    {
        private readonly ServerRuntimeContext _Context;

        public AtomRequestProcessor(ServerRuntimeContext context)
        {
            _Context = context;
        }

        public AtomRouteRequest ParseRequest(HttpContextBase ctx)
        {
            if (ctx.Request.DataAsBytes == null || ctx.Request.ContentLength < 1)
                throw new InvalidOperationException("RequestBodyMissing");

            string json = Encoding.UTF8.GetString(ctx.Request.DataAsBytes);
            AtomRequest request = System.Text.Json.JsonSerializer.Deserialize<AtomRequest>(json, _Context.JsonOptions);
            if (request == null)
                throw new InvalidOperationException("DeserializationError");

            return new AtomRouteRequest
            {
                Data = request.GetDataBytes(),
                Settings = request.Settings
            };
        }

        public CsvProcessorSettings ApplyApiSettings(CsvProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.RowDelimiter != null) defaults.RowDelimiter = api.RowDelimiter;
            if (api.ColumnDelimiter.HasValue) defaults.ColumnDelimiter = api.ColumnDelimiter.Value;
            if (api.HasHeaderRow.HasValue) defaults.HasHeaderRow = api.HasHeaderRow.Value;
            if (api.RowsPerAtom.HasValue) defaults.RowsPerAtom = api.RowsPerAtom.Value;
            return defaults;
        }

        public XlsxProcessorSettings ApplyApiSettings(XlsxProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            if (api.HeaderRowScoreThreshold.HasValue) defaults.HeaderRowScoreThreshold = api.HeaderRowScoreThreshold.Value;
            return defaults;
        }

        public HtmlProcessorSettings ApplyApiSettings(HtmlProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            if (api.ProcessInlineStyles.HasValue) defaults.ProcessInlineStyles = api.ProcessInlineStyles.Value;
            if (api.ProcessMetaTags.HasValue) defaults.ProcessMetaTags = api.ProcessMetaTags.Value;
            if (api.ProcessScripts.HasValue) defaults.ProcessScripts = api.ProcessScripts.Value;
            if (api.ProcessComments.HasValue) defaults.ProcessComments = api.ProcessComments.Value;
            if (api.PreserveWhitespace.HasValue) defaults.PreserveWhitespace = api.PreserveWhitespace.Value;
            if (api.MaxTextLength.HasValue) defaults.MaxTextLength = api.MaxTextLength.Value;
            if (api.ProcessSvg.HasValue) defaults.ProcessSvg = api.ProcessSvg.Value;
            if (api.ExtractDataAttributes.HasValue) defaults.ExtractDataAttributes = api.ExtractDataAttributes.Value;
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            return defaults;
        }

        public JsonProcessorSettings ApplyApiSettings(JsonProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            if (api.MaxDepth.HasValue) defaults.MaxDepth = api.MaxDepth.Value;
            return defaults;
        }

        public MarkdownProcessorSettings ApplyApiSettings(MarkdownProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.Delimiters != null) defaults.Delimiters = api.Delimiters;
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            return defaults;
        }

        public TextProcessorSettings ApplyApiSettings(TextProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.Delimiters != null) defaults.Delimiters = api.Delimiters;
            return defaults;
        }

        public XmlProcessorSettings ApplyApiSettings(XmlProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            if (api.MaxDepth.HasValue) defaults.MaxDepth = api.MaxDepth.Value;
            if (api.IncludeAttributes.HasValue) defaults.IncludeAttributes = api.IncludeAttributes.Value;
            if (api.PreserveWhitespace.HasValue) defaults.PreserveWhitespace = api.PreserveWhitespace.Value;
            return defaults;
        }

        public PdfProcessorSettings ApplyApiSettings(PdfProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            return defaults;
        }

        public DocxProcessorSettings ApplyApiSettings(DocxProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            if (api.IncludeComments.HasValue) defaults.IncludeComments = api.IncludeComments.Value;
            if (api.IncludeFootnotes.HasValue) defaults.IncludeFootnotes = api.IncludeFootnotes.Value;
            if (api.IncludeEndnotes.HasValue) defaults.IncludeEndnotes = api.IncludeEndnotes.Value;
            return defaults;
        }

        public PptxProcessorSettings ApplyApiSettings(PptxProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            if (api.IncludeSpeakerNotes.HasValue) defaults.IncludeSpeakerNotes = api.IncludeSpeakerNotes.Value;
            return defaults;
        }

        public OdtProcessorSettings ApplyApiSettings(OdtProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyOpenDocumentSettings(defaults, api);
            if (api.IncludeFootnotes.HasValue) defaults.IncludeFootnotes = api.IncludeFootnotes.Value;
            if (api.IncludeEndnotes.HasValue) defaults.IncludeEndnotes = api.IncludeEndnotes.Value;
            return defaults;
        }

        public OdsProcessorSettings ApplyApiSettings(OdsProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyOpenDocumentSettings(defaults, api);
            return defaults;
        }

        public OdpProcessorSettings ApplyApiSettings(OdpProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyOpenDocumentSettings(defaults, api);
            if (api.IncludeSpeakerNotes.HasValue) defaults.IncludeSpeakerNotes = api.IncludeSpeakerNotes.Value;
            return defaults;
        }

        public EpubProcessorSettings ApplyApiSettings(EpubProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            return defaults;
        }

        public EmailProcessorSettings ApplyApiSettings(EmailProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            if (api.IncludeAttachments.HasValue) defaults.IncludeAttachments = api.IncludeAttachments.Value;

            // Callers can tighten the limits that protect the server, but not loosen them
            if (api.MaxAttachmentDepth < 0 || api.MaxAttachmentCount < 0 || api.MaxAttachmentBytes < 0)
                throw new InvalidSettingException("MaxAttachmentDepth, MaxAttachmentCount, and MaxAttachmentBytes cannot be negative.");

            if (api.MaxAttachmentDepth.HasValue) defaults.MaxAttachmentDepth = Math.Min(api.MaxAttachmentDepth.Value, defaults.MaxAttachmentDepth);
            if (api.MaxAttachmentCount.HasValue) defaults.MaxAttachmentCount = Math.Min(api.MaxAttachmentCount.Value, defaults.MaxAttachmentCount);
            if (api.MaxAttachmentBytes.HasValue) defaults.MaxAttachmentBytes = Math.Min(api.MaxAttachmentBytes.Value, defaults.MaxAttachmentBytes);
            return defaults;
        }

        public RtfProcessorSettings ApplyApiSettings(RtfProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            return defaults;
        }

        public ImageProcessorSettings ApplyApiSettings(ImageProcessorSettings defaults, ApiProcessorSettings api)
        {
            if (api == null) return defaults;
            ApplyBaseSettings(defaults, api);
            if (api.LineThreshold.HasValue) defaults.LineThreshold = api.LineThreshold.Value;
            if (api.ParagraphThreshold.HasValue) defaults.ParagraphThreshold = api.ParagraphThreshold.Value;
            if (api.HorizontalLineLength.HasValue) defaults.HorizontalLineLength = api.HorizontalLineLength.Value;
            if (api.VerticalLineLength.HasValue) defaults.VerticalLineLength = api.VerticalLineLength.Value;
            if (api.TableMinArea.HasValue) defaults.TableMinArea = api.TableMinArea.Value;
            if (api.ColumnAlignmentTolerance.HasValue) defaults.ColumnAlignmentTolerance = api.ColumnAlignmentTolerance.Value;
            if (api.ProximityThreshold.HasValue) defaults.ProximityThreshold = api.ProximityThreshold.Value;
            return defaults;
        }

        public ImageProcessorSettings BuildImageSettings(ApiProcessorSettings api)
        {
            ImageProcessorSettings imageSettings = new ImageProcessorSettings
            {
                TesseractDataDirectory = _Context.Settings.Tesseract.DataDirectory,
                TesseractLanguage = GetLanguage(api),
            };
            return ApplyApiSettings(imageSettings, api);
        }

        public string GetLanguage(ApiProcessorSettings api)
        {
            if (String.IsNullOrEmpty(api?.TesseractLanguage)) return _Context.Settings.Tesseract.Language;

            try
            {
                TesseractEngineFactory.Validate(_Context.Settings.Tesseract.DataDirectory, api.TesseractLanguage);
                return api.TesseractLanguage;
            }
            catch (Exception e) when (e is ArgumentException || e is FileNotFoundException)
            {
                throw new InvalidSettingException(e.Message, e);
            }
        }

        public void ApplyChunking(List<Atom> atoms, ChunkingConfiguration config)
        {
            if (config == null) return;
            if (!config.Enable) return;

            ChunkingEngine engine = new ChunkingEngine();

            foreach (Atom atom in atoms)
            {
                List<List<string>> tableData = null;
                if (atom.Table != null)
                    tableData = ChunkingEngine.SerializableDataTableToList(atom.Table);

                List<DocumentAtom.Core.Chunking.Chunk> chunks = engine.Chunk(
                    atom.Type,
                    atom.Text,
                    atom.OrderedList,
                    atom.UnorderedList,
                    tableData,
                    config);

                if (chunks != null && chunks.Count > 0)
                    atom.Chunks = chunks;
            }

            // The atom routes atomize a document into separate header and body atoms before chunking, so
            // an individual atom's text never carries both a heading and its section body. As a result the
            // chunking engine cannot infer a header breadcrumb per chunk. Recover it from the atom hierarchy
            // (ParentGUID/Quarks + HeaderLevel) that the processor already built, and stamp HeaderContext
            // onto each chunk. Only null/empty values are filled, so engine-computed breadcrumbs (from
            // whole-document or DataIngestion chunking) are preserved.
            string separator = string.IsNullOrEmpty(config.HeaderContextSeparator) ? " > " : config.HeaderContextSeparator;
            StampHeaderContext(atoms, new List<string>(), separator);
        }

        private static void StampHeaderContext(List<Atom> atoms, List<string> breadcrumb, string separator)
        {
            if (atoms == null) return;

            foreach (Atom atom in atoms)
            {
                List<string> path = breadcrumb;

                if (atom.HeaderLevel.HasValue && atom.HeaderLevel.Value > 0)
                {
                    string title = CleanHeaderTitle(atom.Text);
                    if (!string.IsNullOrEmpty(title))
                    {
                        path = new List<string>(breadcrumb);
                        path.Add(title);
                    }
                }

                if (path.Count > 0 && atom.Chunks != null && atom.Chunks.Count > 0)
                {
                    string headerContext = string.Join(separator, path);
                    foreach (DocumentAtom.Core.Chunking.Chunk chunk in atom.Chunks)
                    {
                        if (string.IsNullOrEmpty(chunk.HeaderContext))
                            chunk.HeaderContext = headerContext;
                    }
                }

                if (atom.Quarks != null && atom.Quarks.Count > 0)
                    StampHeaderContext(atom.Quarks, path, separator);
            }
        }

        private static string CleanHeaderTitle(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            string trimmed = text.Trim();
            int index = 0;
            while (index < trimmed.Length && trimmed[index] == '#') index++;
            return trimmed.Substring(index).Trim();
        }

        private static void ApplyOpenDocumentSettings(OpenDocumentProcessorSettings defaults, ApiProcessorSettings api)
        {
            ApplyBaseSettings(defaults, api);
            if (api.BuildHierarchy.HasValue) defaults.BuildHierarchy = api.BuildHierarchy.Value;
            if (api.IncludeComments.HasValue) defaults.IncludeComments = api.IncludeComments.Value;
        }

        private static void ApplyBaseSettings(ProcessorSettingsBase defaults, ApiProcessorSettings api)
        {
            if (api == null) return;
            if (api.TrimText.HasValue) defaults.TrimText = api.TrimText.Value;
            if (api.RemoveBinaryFromText.HasValue) defaults.RemoveBinaryFromText = api.RemoveBinaryFromText.Value;
            if (api.ExtractAtomsFromImages.HasValue) defaults.ExtractAtomsFromImages = api.ExtractAtomsFromImages.Value;
            if (api.Chunking != null) defaults.Chunking = api.Chunking;
        }
    }

    internal sealed class AtomRouteRequest
    {
        public byte[] Data { get; set; } = null;

        public ApiProcessorSettings Settings { get; set; } = null;
    }
}
