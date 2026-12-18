namespace DocumentAtom.Testing.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Core.Metadata;
    using DocumentAtom.Core.TypeDetection;
    using DocumentAtom.Documents.Excel;
    using DocumentAtom.Documents.Metadata;
    using DocumentAtom.Documents.Ocr;
    using DocumentAtom.Documents.Pdf;
    using DocumentAtom.Documents.PowerPoint;
    using DocumentAtom.Documents.Word;
    using Touchstone.Core;

    /// <summary>
    /// Suites covering speaker notes, Word annotations, document metadata, and OCR languages.
    /// </summary>
    internal static class OfficeContentSuites
    {
        internal static TestSuiteDescriptor SpeakerNotes()
        {
            return new SuiteBuilder("Documents.SpeakerNotes")
                .Case("Emitted", "Speaker notes are returned with their slide number and origin", () =>
                {
                    List<Atom> atoms = Pptx(Fixtures.Pptx("Remember this.\nAnd this.", null, "Third notes."), new PptxProcessorSettings { BuildHierarchy = false });
                    List<Atom> notes = atoms.Where(a => a.Origin == AtomOriginEnum.Notes).ToList();
                    Check.Equal("Remember this.|And this.|Third notes.", String.Join("|", notes.Select(n => n.Text)));
                    Check.Equal("1|1|3", String.Join("|", notes.Select(n => n.PageNumber)));
                    Check.True(atoms.Any(a => a.Text == "Body 2" && a.Origin != AtomOriginEnum.Notes), "body text must remain");
                })
                .Case("Placeholders", "Slide number, date, header, footer, and slide image placeholders are excluded", () =>
                {
                    string json = JsonSerializer.Serialize(Pptx(Fixtures.Pptx("Note"), new PptxProcessorSettings()));
                    foreach (string excluded in new[] { "\"99\"", "1/1/2026", "HEADER", "FOOTER", "IMAGE" }) Check.DoesNotContain(excluded, json);
                })
                .Case("Hierarchy", "With hierarchy enabled, every note is still returned once", () =>
                {
                    List<Atom> atoms = Flatten(Pptx(Fixtures.Pptx("One", "Two"), new PptxProcessorSettings { BuildHierarchy = true }));
                    Check.Equal("One|Two", String.Join("|", atoms.Where(a => a.Origin == AtomOriginEnum.Notes).Select(a => a.Text)));
                })
                .Case("Disabled", "Speaker notes can be turned off", () =>
                    Check.False(Pptx(Fixtures.Pptx("One"), new PptxProcessorSettings { BuildHierarchy = false, IncludeSpeakerNotes = false }).Any(a => a.Origin == AtomOriginEnum.Notes)))
                .Case("None", "A presentation without notes has no note atoms", () =>
                {
                    List<Atom> atoms = Pptx(Fixtures.Pptx((string?)null), new PptxProcessorSettings { BuildHierarchy = false });
                    Check.NotEmpty(atoms);
                    Check.False(atoms.Any(a => a.Origin == AtomOriginEnum.Notes));
                })
                .Build("PowerPoint speaker notes");
        }

        internal static TestSuiteDescriptor WordAnnotations()
        {
            return new SuiteBuilder("Documents.WordAnnotations")
                .Case("Comment", "A comment has its author, date, commented text, and commented atom", () =>
                {
                    List<Atom> atoms = Docx(Fixtures.Docx(true), new DocxProcessorSettings { BuildHierarchy = false });
                    Atom comment = Check.Single(atoms.Where(a => a.Origin == AtomOriginEnum.Comment));
                    Check.Equal("Please check this.", comment.Text);
                    Check.Equal("Bob", comment.Author);
                    Check.Equal(new DateTime(2026, 3, 4, 5, 6, 7), comment.Created!.Value);
                    Check.Equal("commented words", comment.ReferenceText);
                    Check.Contains("commented words", atoms.Single(a => a.GUID == comment.ReferenceGUID).Text);
                })
                .Case("Notes", "Footnotes and endnotes refer to their paragraph, and separators are skipped", () =>
                {
                    List<Atom> atoms = Docx(Fixtures.Docx(true), new DocxProcessorSettings { BuildHierarchy = false });
                    Atom footnote = Check.Single(atoms.Where(a => a.Origin == AtomOriginEnum.Footnote));
                    Atom endnote = Check.Single(atoms.Where(a => a.Origin == AtomOriginEnum.Endnote));
                    Check.Equal("A footnote.", footnote.Text);
                    Check.Equal("An endnote.", endnote.Text);
                    Check.Equal("Second paragraph.", footnote.ReferenceText);
                    Check.Contains("Second paragraph.", atoms.Single(a => a.GUID == endnote.ReferenceGUID).Text);
                    Check.DoesNotContain("SEPARATOR", JsonSerializer.Serialize(atoms));
                })
                .Case("Disabled", "Each kind of annotation can be turned off", () =>
                {
                    List<Atom> atoms = Docx(Fixtures.Docx(true), new DocxProcessorSettings { BuildHierarchy = false, IncludeComments = false, IncludeFootnotes = false, IncludeEndnotes = false });
                    Check.Count(2, atoms);
                })
                .Case("None", "A document without annotations returns only its body", () =>
                {
                    List<Atom> atoms = Docx(Fixtures.Docx(false), new DocxProcessorSettings { BuildHierarchy = false });
                    Check.Equal("Before|Second paragraph.", String.Join("|", atoms.Select(a => a.Text.Trim())));
                })
                .Case("Json", "Properties that do not apply are omitted from JSON", () =>
                {
                    string json = JsonSerializer.Serialize(new Atom { Type = AtomTypeEnum.Text, Text = "x" });
                    foreach (string name in new[] { "Origin", "Author", "Created", "ReferenceGUID", "ReferenceText", "SourceName" })
                        Check.DoesNotContain("\"" + name + "\"", json);
                    Check.Contains("\"Origin\":" + (int)AtomOriginEnum.Comment, JsonSerializer.Serialize(new Atom { Origin = AtomOriginEnum.Comment }));
                })
                .Case("ZipBomb", "Word, Excel, and PowerPoint files that exceed the decompressed size limit are rejected", () =>
                {
                    byte[] docx = Fixtures.AddBomb(Fixtures.Docx(false), "word/media/a.bin", 5000000);
                    byte[] pptx = Fixtures.AddBomb(Fixtures.Pptx("x"), "ppt/media/a.bin", 5000000);
                    Check.Throws<InvalidDataException>(() => Docx(docx, new DocxProcessorSettings { MaxArchiveBytes = 1000000 }));
                    Check.Throws<InvalidDataException>(() => Pptx(pptx, new PptxProcessorSettings { MaxArchiveBytes = 1000000 }));
                    Check.Throws<InvalidDataException>(() =>
                    {
                        using XlsxProcessor p = new XlsxProcessor(new XlsxProcessorSettings { MaxArchiveBytes = 1000000 });
                        p.Extract(docx).ToList();
                    });
                    Check.NotEmpty(Docx(docx, new DocxProcessorSettings()));
                })
                .Build("Word comments, footnotes, and endnotes");
        }

        internal static TestSuiteDescriptor Metadata()
        {
            return new SuiteBuilder("Documents.Metadata")
                .Case("Docx", "Word metadata is normalized", () =>
                {
                    DocumentMetadata m = DocumentMetadataReader.Read(Fixtures.Docx(false));
                    Check.Equal(DocumentTypeEnum.Docx, m.Type.Type);
                    Check.Equal("Plan", m.Title);
                    Check.Equal("Alice", m.Author);
                    Check.Equal("Test Writer", m.Application);
                    Check.Equal(new DateTime(2026, 1, 2, 3, 4, 5), m.Created!.Value);
                    Check.Equal(new DateTime(2026, 2, 3, 4, 5, 6), m.Modified!.Value);
                    Check.Equal("Plan", m.Properties["title"]);
                })
                .Case("Pdf", "PDF metadata includes the creation and modification dates", () =>
                {
                    UglyToad.PdfPig.Writer.PdfDocumentBuilder builder = new UglyToad.PdfPig.Writer.PdfDocumentBuilder();
                    builder.DocumentInformation.Title = "Report";
                    builder.DocumentInformation.Author = "Alice";
                    builder.DocumentInformation.CreationDate = "D:20260102030405Z";
                    builder.DocumentInformation.ModifiedDate = "D:20260203040506+02'00'";
                    builder.AddPage(100, 100);
                    DocumentMetadata m = DocumentMetadataReader.Read(builder.Build());
                    Check.Equal("Report", m.Title);
                    Check.Equal("Alice", m.Author);
                    Check.Equal(new DateTime(2026, 1, 2, 3, 4, 5), m.Created!.Value);
                    Check.Equal(new DateTime(2026, 2, 3, 2, 5, 6), m.Modified!.Value);
                })
                .Case("Rtf", "RTF metadata is read from the information group only", () =>
                {
                    DocumentMetadata m = DocumentMetadataReader.Read(System.Text.Encoding.ASCII.GetBytes(
                        "{\\rtf1\\ansi\\ansicpg1252\\titlepg{\\info{\\title Caf\\'e9 \\u8364? \\{x\\}}{\\author Alice}{\\operator Bob}{\\creatim\\yr2026\\mo1\\dy2\\hr3\\min4}{\\revtim\\yr2026\\mo99}}Hello {\\author Eve}\\par}"));
                    Check.Equal(DocumentTypeEnum.Rtf, m.Type.Type);
                    Check.Equal("Café € {x}", m.Title);
                    Check.Equal("Alice", m.Author);
                    Check.Equal("Bob", m.LastModifiedBy);
                    Check.Equal(new DateTime(2026, 1, 2, 3, 4, 0), m.Created!.Value);
                    Check.Null(m.Modified);
                })
                .Case("RtfWithout", "RTF without an information group has no metadata", () =>
                {
                    DocumentMetadata m = DocumentMetadataReader.Read(System.Text.Encoding.ASCII.GetBytes(SampleData.Rtf));
                    Check.Null(m.Title);
                    Check.Empty(m.Properties);
                })
                .Case("OpenDocument", "OpenDocument metadata distinguishes the author from the last editor", () =>
                {
                    DocumentMetadata m = DocumentMetadataReader.Read(Fixtures.Odt());
                    Check.Equal("ODF title", m.Title);
                    Check.Equal("Alice", m.Author);
                    Check.Equal("Bob", m.LastModifiedBy);
                    Check.Equal(new DateTime(2026, 2, 3, 4, 5, 6), m.Modified!.Value);
                })
                .Case("Epub", "EPUB metadata is read", () =>
                {
                    DocumentMetadata m = DocumentMetadataReader.Read(Fixtures.Epub());
                    Check.Equal("A Book", m.Title);
                    Check.Equal("Alice", m.Author);
                    Check.Equal("en", m.Language);
                    Check.Equal(new DateTime(2026, 2, 3, 4, 5, 6), m.Modified!.Value);
                })
                .Case("Email", "Email metadata is read from EML and MSG messages", () =>
                {
                    DocumentMetadata eml = DocumentMetadataReader.Read(Fixtures.Eml("x", null));
                    Check.Equal("Café plans", eml.Title);
                    Check.Equal(new DateTime(2026, 1, 2, 8, 0, 0), eml.Created!.Value);
                    Check.Contains("alice@example.com", eml.Author);
                    DocumentMetadata msg = DocumentMetadataReader.Read(Fixtures.Msg());
                    Check.Equal(DocumentTypeEnum.Msg, msg.Type.Type);
                    Check.Equal("Outlook plans", msg.Title);
                })
                .Case("Unsupported", "Other types return only the type", () =>
                {
                    DocumentMetadata m = DocumentMetadataReader.Read(SampleData.TextBytes());
                    Check.Equal(DocumentTypeEnum.Text, m.Type.Type);
                    Check.Empty(m.Properties);
                })
                .Case("Empty", "Empty data is rejected", () => Check.Throws<ArgumentNullException>(() => DocumentMetadataReader.Read(Array.Empty<byte>())))
                .Build("Document metadata");
        }

        internal static TestSuiteDescriptor OcrLanguage()
        {
            return new SuiteBuilder("Documents.OcrLanguage")
                .Case("Missing", "A missing language names the file that was not found", () =>
                {
                    FileNotFoundException e = Check.Throws<FileNotFoundException>(() => new ImageContentExtractor(DataDirectory("eng"), "eng+deu"));
                    Check.Contains("deu.traineddata", e.Message);
                    Check.DoesNotContain("eng.traineddata", e.Message);
                })
                .Case("Multiple", "Several installed languages are accepted", () => TesseractEngineFactory.Validate(DataDirectory("eng", "deu"), "eng+deu"))
                .Case("Malformed", "Malformed languages and paths are rejected", () =>
                {
                    string directory = DataDirectory("eng");
                    foreach (string language in new[] { "../eng", "/etc/eng", "eng+", "+eng", "eng deu", "a/../eng", "eng\n", "eng\\x" })
                        Check.Throws<ArgumentException>(() => TesseractEngineFactory.Validate(directory, language), "must reject " + language);
                })
                .Case("TallWord", "A word that is taller than the first word of its line is kept", () =>
                {
                    ExtractionResult result = new ExtractionResult { TextElements = new List<TextElement>() };
                    ImageContentExtractor.ProcessTextContent(
                        new List<TextElement>
                        {
                            new TextElement { Text = "Größe", Bounds = new System.Drawing.Rectangle(0, 10, 50, 40) },
                            new TextElement { Text = "Übermäßig", Bounds = new System.Drawing.Rectangle(60, 2, 90, 50) },
                            new TextElement { Text = "Straße", Bounds = new System.Drawing.Rectangle(160, 10, 60, 40) }
                        },
                        result);
                    Check.Equal("Größe Übermäßig Straße", Check.Single(result.TextElements).Text);
                })
                .Build("OCR language selection");
        }

        private static string DataDirectory(params string[] languages)
        {
            string directory = Path.Combine(Workspace.Root, "tessdata-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            foreach (string language in languages) File.WriteAllText(Path.Combine(directory, language + ".traineddata"), String.Empty);
            return directory;
        }

        private static List<Atom> Docx(byte[] data, DocxProcessorSettings settings)
        {
            using DocxProcessor p = new DocxProcessor(settings);
            return p.Extract(data).ToList();
        }

        private static List<Atom> Pptx(byte[] data, PptxProcessorSettings settings)
        {
            using PptxProcessor p = new PptxProcessor(settings);
            return p.Extract(data).ToList();
        }

        internal static List<Atom> Flatten(IEnumerable<Atom> atoms)
        {
            return atoms.SelectMany(a => new[] { a }.Concat(a.Quarks == null ? Array.Empty<Atom>() : Flatten(a.Quarks))).ToList();
        }
    }
}
