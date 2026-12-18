namespace DocumentAtom.Testing.Shared
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text;
    using DocumentFormat.OpenXml;
    using DocumentFormat.OpenXml.Packaging;
    using A = DocumentFormat.OpenXml.Drawing;
    using P = DocumentFormat.OpenXml.Presentation;
    using W = DocumentFormat.OpenXml.Wordprocessing;

    /// <summary>
    /// Builds small documents in memory, so that binary files need not be kept in source control.
    /// </summary>
    internal static class Fixtures
    {
        internal const string OdfNamespaces =
            "xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" xmlns:text=\"urn:oasis:names:tc:opendocument:xmlns:text:1.0\" " +
            "xmlns:table=\"urn:oasis:names:tc:opendocument:xmlns:table:1.0\" xmlns:draw=\"urn:oasis:names:tc:opendocument:xmlns:drawing:1.0\" " +
            "xmlns:presentation=\"urn:oasis:names:tc:opendocument:xmlns:presentation:1.0\" xmlns:style=\"urn:oasis:names:tc:opendocument:xmlns:style:1.0\" " +
            "xmlns:meta=\"urn:oasis:names:tc:opendocument:xmlns:meta:1.0\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:xlink=\"http://www.w3.org/1999/xlink\"";

        #region Archives

        /// <summary>Builds a ZIP archive from alternating names and text contents.</summary>
        internal static byte[] Zip(params string[] namesAndContents)
        {
            MemoryStream ms = new MemoryStream();
            using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                for (int i = 0; i < namesAndContents.Length; i += 2)
                {
                    // The mimetype entry of EPUB and OpenDocument files is not compressed
                    CompressionLevel level = namesAndContents[i] == "mimetype" ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
                    using Stream stream = zip.CreateEntry(namesAndContents[i], level).Open();
                    stream.Write(Encoding.UTF8.GetBytes(namesAndContents[i + 1]));
                }
            }

            return ms.ToArray();
        }

        /// <summary>Adds an entry of zeros, which compresses to a small fraction of its size.</summary>
        internal static byte[] AddBomb(byte[] archive, string name, int size)
        {
            MemoryStream ms = new MemoryStream();
            ms.Write(archive);
            using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Update, true))
            {
                using Stream stream = zip.CreateEntry(name, CompressionLevel.SmallestSize).Open();
                stream.Write(new byte[size]);
            }

            return ms.ToArray();
        }

        #endregion

        #region Word

        /// <summary>Builds a Word document, optionally with a comment, a footnote, and an endnote.</summary>
        internal static byte[] Docx(bool annotations)
        {
            MemoryStream ms = new MemoryStream();
            using (WordprocessingDocument doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
            {
                MainDocumentPart main = doc.AddMainDocumentPart();
                doc.PackageProperties.Title = "Plan";
                doc.PackageProperties.Creator = "Alice";
                doc.PackageProperties.Created = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
                doc.PackageProperties.Modified = new DateTime(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc);
                doc.AddExtendedFilePropertiesPart().Properties = new DocumentFormat.OpenXml.ExtendedProperties.Properties(
                    new DocumentFormat.OpenXml.ExtendedProperties.Application("Test Writer"));

                W.Paragraph first = new W.Paragraph(Run("Before "));
                W.Paragraph second = new W.Paragraph(Run("Second paragraph."));

                if (annotations)
                {
                    first.Append(
                        new W.CommentRangeStart { Id = "0" },
                        Run("commented words"),
                        new W.CommentRangeEnd { Id = "0" },
                        new W.Run(new W.CommentReference { Id = "0" }));
                    second.Append(new W.Run(new W.FootnoteReference { Id = 2 }), new W.Run(new W.EndnoteReference { Id = 2 }));

                    main.AddNewPart<WordprocessingCommentsPart>().Comments = new W.Comments(
                        new W.Comment(new W.Paragraph(Run("Please check this.")))
                        {
                            Id = "0",
                            Author = "Bob",
                            Date = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc)
                        });
                    main.AddNewPart<FootnotesPart>().Footnotes = new W.Footnotes(
                        new W.Footnote(new W.Paragraph(Run("SEPARATOR"))) { Id = 0, Type = W.FootnoteEndnoteValues.Separator },
                        new W.Footnote(new W.Paragraph(Run("SEPARATOR"))) { Id = 1, Type = W.FootnoteEndnoteValues.ContinuationSeparator },
                        new W.Footnote(new W.Paragraph(Run("A footnote."))) { Id = 2 });
                    main.AddNewPart<EndnotesPart>().Endnotes = new W.Endnotes(
                        new W.Endnote(new W.Paragraph(Run("SEPARATOR"))) { Id = 0, Type = W.FootnoteEndnoteValues.Separator },
                        new W.Endnote(new W.Paragraph(Run("An endnote."))) { Id = 2 });
                }

                main.Document = new W.Document(new W.Body(first, second));
            }

            return ms.ToArray();
        }

        private static W.Run Run(string text)
        {
            return new W.Run(new W.Text(text) { Space = SpaceProcessingModeValues.Preserve });
        }

        #endregion

        #region PowerPoint

        /// <summary>Builds a presentation with one slide for each item.  Slides whose item is null have no notes.</summary>
        internal static byte[] Pptx(params string?[] notes)
        {
            MemoryStream ms = new MemoryStream();
            using (PresentationDocument doc = PresentationDocument.Create(ms, PresentationDocumentType.Presentation))
            {
                doc.PackageProperties.Title = "Deck";
                PresentationPart main = doc.AddPresentationPart();
                P.SlideIdList ids = new P.SlideIdList();
                main.Presentation = new P.Presentation(ids);

                for (int i = 0; i < notes.Length; i++)
                {
                    SlidePart slide = main.AddNewPart<SlidePart>();
                    slide.Slide = new P.Slide(new P.CommonSlideData(Tree(
                        Shape(2, P.PlaceholderValues.Title, "Slide " + (i + 1)),
                        Shape(3, null, "Body " + (i + 1)))));
                    ids.Append(new P.SlideId { Id = (uint)(256 + i), RelationshipId = main.GetIdOfPart(slide) });

                    if (notes[i] == null) continue;
                    slide.AddNewPart<NotesSlidePart>().NotesSlide = new P.NotesSlide(new P.CommonSlideData(Tree(
                        Shape(2, P.PlaceholderValues.SlideImage, "IMAGE"),
                        Shape(3, P.PlaceholderValues.Body, notes[i]!.Split('\n')),
                        Shape(4, P.PlaceholderValues.SlideNumber, "99"),
                        Shape(5, P.PlaceholderValues.DateAndTime, "1/1/2026"),
                        Shape(6, P.PlaceholderValues.Header, "HEADER"),
                        Shape(7, P.PlaceholderValues.Footer, "FOOTER"))));
                }
            }

            return ms.ToArray();
        }

        private static P.ShapeTree Tree(params OpenXmlElement[] shapes)
        {
            P.ShapeTree ret = new P.ShapeTree(
                new P.NonVisualGroupShapeProperties(
                    new P.NonVisualDrawingProperties { Id = 1, Name = String.Empty },
                    new P.NonVisualGroupShapeDrawingProperties(),
                    new P.ApplicationNonVisualDrawingProperties()),
                new P.GroupShapeProperties());
            ret.Append(shapes);
            return ret;
        }

        private static P.Shape Shape(uint id, P.PlaceholderValues? placeholder, params string[] paragraphs)
        {
            P.ApplicationNonVisualDrawingProperties properties = new P.ApplicationNonVisualDrawingProperties();
            if (placeholder != null) properties.Append(new P.PlaceholderShape { Type = placeholder.Value });

            P.TextBody body = new P.TextBody(new A.BodyProperties(), new A.ListStyle());
            foreach (string paragraph in paragraphs) body.Append(new A.Paragraph(new A.Run(new A.Text(paragraph))));

            return new P.Shape(
                new P.NonVisualShapeProperties(
                    new P.NonVisualDrawingProperties { Id = id, Name = "Shape " + id },
                    new P.NonVisualShapeDrawingProperties(),
                    properties),
                new P.ShapeProperties(),
                body);
        }

        #endregion

        #region OpenDocument

        internal static byte[] Odf(string kind, string body, string styles = "", string prolog = "")
        {
            return Zip(
                "mimetype", "application/vnd.oasis.opendocument." + kind,
                "content.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" + prolog + "<office:document-content " + OdfNamespaces + "><office:automatic-styles>" + styles +
                    "</office:automatic-styles><office:body><office:" + kind + ">" + body + "</office:" + kind + "></office:body></office:document-content>",
                "meta.xml", "<office:document-meta " + OdfNamespaces + "><office:meta><dc:title>ODF title</dc:title><meta:initial-creator>Alice</meta:initial-creator>" +
                    "<dc:creator>Bob</dc:creator><meta:creation-date>2026-01-02T03:04:05</meta:creation-date><dc:date>2026-02-03T04:05:06</dc:date></office:meta></office:document-meta>",
                "META-INF/manifest.xml", "<manifest:manifest xmlns:manifest=\"urn:oasis:names:tc:opendocument:xmlns:manifest:1.0\"/>");
        }

        internal static byte[] Odt()
        {
            return Odf("text",
                "<text:h text:outline-level=\"1\">Chapter</text:h>" +
                "<text:p>Intro<text:note text:note-class=\"footnote\"><text:note-citation>1</text:note-citation><text:note-body><text:p>A footnote.</text:p></text:note-body></text:note>" +
                "<text:s text:c=\"2\"/>text.<office:annotation><dc:creator>Bob</dc:creator><dc:date>2026-03-04T05:06:07</dc:date><text:p>A comment.</text:p></office:annotation></text:p>" +
                "<text:h text:outline-level=\"2\">Section</text:h>" +
                "<text:list text:style-name=\"L1\"><text:list-item><text:p>one</text:p></text:list-item><text:list-item><text:p>two</text:p></text:list-item></text:list>" +
                "<text:list text:style-name=\"L2\"><text:list-item><text:p>dot</text:p></text:list-item></text:list>" +
                "<table:table table:name=\"T\"><table:table-row><table:table-cell><text:p>Name</text:p></table:table-cell><table:table-cell><text:p>Age</text:p></table:table-cell></table:table-row>" +
                "<table:table-row><table:table-cell><text:p>Ann</text:p></table:table-cell><table:table-cell><text:p>30</text:p></table:table-cell></table:table-row></table:table>" +
                "<text:p>Last.</text:p>",
                "<text:list-style style:name=\"L1\"><text:list-level-style-number text:level=\"1\"/></text:list-style>" +
                "<text:list-style style:name=\"L2\"><text:list-level-style-bullet text:level=\"1\"/></text:list-style>");
        }

        internal static string OdsCell(string value, string attributes = "")
        {
            return "<table:table-cell " + attributes + " office:value-type=\"string\"><text:p>" + value + "</text:p></table:table-cell>";
        }

        internal static byte[] Ods()
        {
            return Odf("spreadsheet",
                "<table:table table:name=\"People\"><table:table-row>" + OdsCell("Name") + OdsCell("City") + "</table:table-row>" +
                "<table:table-row>" + OdsCell("Ann") + OdsCell("Oslo") + "</table:table-row>" +
                "<table:table-row table:number-rows-repeated=\"1048574\"><table:table-cell table:number-columns-repeated=\"16384\"/></table:table-row></table:table>" +
                "<table:table table:name=\"Other\"><table:table-row>" + OdsCell("x", "table:number-columns-repeated=\"3\"") + "</table:table-row></table:table>");
        }

        internal static byte[] Odp()
        {
            return Odf("presentation",
                "<draw:page draw:name=\"p1\"><draw:frame presentation:class=\"title\"><draw:text-box><text:p>First slide</text:p></draw:text-box></draw:frame>" +
                "<draw:frame presentation:class=\"outline\"><draw:text-box><text:list><text:list-item><text:p>point</text:p></text:list-item></text:list></draw:text-box></draw:frame>" +
                "<presentation:notes><draw:page-thumbnail/><draw:frame presentation:class=\"notes\"><draw:text-box><text:p>Say hello.</text:p></draw:text-box></draw:frame>" +
                "<draw:frame presentation:class=\"page-number\"><draw:text-box><text:p>99</text:p></draw:text-box></draw:frame></presentation:notes></draw:page>" +
                "<draw:page draw:name=\"p2\"><draw:frame presentation:class=\"title\"><draw:text-box><text:p>Second slide</text:p></draw:text-box></draw:frame></draw:page>");
        }

        #endregion

        #region Epub

        internal static byte[] Epub(string secondHref = "two.xhtml")
        {
            return Zip(
                "mimetype", "application/epub+zip",
                "META-INF/container.xml", "<container version=\"1.0\" xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\"><rootfiles><rootfile full-path=\"OEBPS/book.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles></container>",
                "OEBPS/book.opf", "<package xmlns=\"http://www.idpf.org/2007/opf\" version=\"3.0\"><metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:title>A Book</dc:title><dc:creator>Alice</dc:creator><dc:language>en</dc:language>" +
                    "<meta property=\"dcterms:modified\">2026-02-03T04:05:06Z</meta></metadata><manifest>" +
                    "<item id=\"b\" href=\"" + secondHref + "\" media-type=\"application/xhtml+xml\"/><item id=\"a\" href=\"text/one.xhtml\" media-type=\"application/xhtml+xml\"/></manifest>" +
                    "<spine><itemref idref=\"a\"/><itemref idref=\"b\"/></spine></package>",
                // Stored in the opposite of reading order
                "OEBPS/two.xhtml", "<html xmlns=\"http://www.w3.org/1999/xhtml\"><body><h1>Two</h1><table><tr><th>K</th></tr><tr><td>V</td></tr></table></body></html>",
                "OEBPS/text/one.xhtml", "<html xmlns=\"http://www.w3.org/1999/xhtml\"><head><title>t</title></head><body><h1>One</h1><p>Opening.</p><h2>Part</h2><ul><li>a</li><li>b</li></ul></body></html>");
        }

        #endregion

        #region Email

        /// <summary>Builds an EML message.  Attachments alternate between names and base64-encoded contents.</summary>
        internal static byte[] Eml(string? plain, string? html, params string[] attachments)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("From: Alice <alice@example.com>\r\nTo: Bob <bob@example.com>\r\nCc: carol@example.com\r\nSubject: =?utf-8?Q?Caf=C3=A9_plans?=\r\n");
            sb.Append("Date: Fri, 02 Jan 2026 10:00:00 +0200\r\nMessage-ID: <m1@example.com>\r\nIn-Reply-To: <m0@example.com>\r\nReferences: <r1@example.com> <m0@example.com>\r\nMIME-Version: 1.0\r\n");
            sb.Append("Content-Type: multipart/mixed; boundary=outer\r\n\r\n--outer\r\nContent-Type: multipart/alternative; boundary=inner\r\n\r\n");
            if (plain != null) sb.Append("--inner\r\nContent-Type: text/plain; charset=utf-8\r\n\r\n" + plain + "\r\n");
            if (html != null) sb.Append("--inner\r\nContent-Type: text/html; charset=utf-8\r\n\r\n" + html + "\r\n");
            sb.Append("--inner--\r\n");

            for (int i = 0; i < attachments.Length; i += 2)
            {
                sb.Append("--outer\r\nContent-Type: application/octet-stream\r\nContent-Transfer-Encoding: base64\r\nContent-Disposition: attachment; filename=\"" + attachments[i] + "\"\r\n\r\n");
                string data = attachments[i + 1];
                for (int j = 0; j < data.Length; j += 76) sb.Append(data, j, Math.Min(76, data.Length - j)).Append("\r\n");
            }

            sb.Append("--outer--\r\n");
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        internal static string Base64(string text)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        }

        /// <summary>Builds an Outlook message with a recipient, a text attachment, and an embedded message.</summary>
        internal static byte[] Msg()
        {
            OleNode root = new OleNode("Root Entry");
            root.Add(new OleNode("__nameid_version1.0").Add(new OleNode("__substg1.0_00020102", new byte[16])));
            root.Add(Properties(32, DateProperty(new DateTime(2026, 1, 2, 8, 0, 0, DateTimeKind.Utc))));
            root.AddString("0037", "Outlook plans").AddString("0C1A", "Alice").AddString("5D01", "alice@example.com");
            root.AddString("1035", "<m1@example.com>").AddString("1042", "<m0@example.com>").AddString("1039", "<r1@example.com> <m0@example.com>");

            // Larger than the limit below which data is kept in the mini stream
            root.AddString("1000", "Hello from Outlook.\r\n\r\n" + String.Join(" ", Enumerable.Repeat("filler", 500)));

            root.Add(new OleNode("__recip_version1.0_#00000000").Add(Properties(8, IntegerProperty(0x0C15, 1))).AddString("3001", "Bob").AddString("39FE", "bob@example.com"));
            root.Add(new OleNode("__recip_version1.0_#00000001").Add(Properties(8, IntegerProperty(0x0C15, 2))).AddString("3001", "Carol").AddString("39FE", "carol@example.com"));
            root.Add(new OleNode("__attach_version1.0_#00000000").Add(Properties(8)).AddString("3707", "note.txt").AddBinary("3701", Encoding.UTF8.GetBytes("Attached note.")));

            OleNode embedded = new OleNode("__substg1.0_3701000D");
            embedded.Add(Properties(24)).AddString("0037", "Inner").AddString("1000", "Inner body.");
            root.Add(new OleNode("__attach_version1.0_#00000001").Add(Properties(8)).AddString("3001", "Inner").Add(embedded));
            return OleWriter.Write(root);
        }

        /// <summary>Builds an OLE compound file that contains a single stream.</summary>
        internal static byte[] Ole(string streamName)
        {
            return OleWriter.Write(new OleNode("Root Entry").Add(new OleNode(streamName, new byte[600])));
        }

        private static OleNode Properties(int headerSize, params byte[][] entries)
        {
            return new OleNode("__properties_version1.0", new byte[headerSize].Concat(entries.SelectMany(e => e)).ToArray());
        }

        private static byte[] DateProperty(DateTime value)
        {
            byte[] ret = new byte[16];
            BinaryPrimitives.WriteUInt32LittleEndian(ret, 0x00390040);
            BinaryPrimitives.WriteInt64LittleEndian(ret.AsSpan(8), value.ToFileTimeUtc());
            return ret;
        }

        private static byte[] IntegerProperty(ushort id, int value)
        {
            byte[] ret = new byte[16];
            BinaryPrimitives.WriteUInt16LittleEndian(ret, 0x0003);
            BinaryPrimitives.WriteUInt16LittleEndian(ret.AsSpan(2), id);
            BinaryPrimitives.WriteInt32LittleEndian(ret.AsSpan(8), value);
            return ret;
        }

        #endregion
    }
}
