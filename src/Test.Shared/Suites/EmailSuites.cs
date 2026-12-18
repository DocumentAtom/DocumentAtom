namespace DocumentAtom.Testing.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Core.TypeDetection;
    using DocumentAtom.Documents.Email;
    using Touchstone.Core;

    /// <summary>
    /// Suites covering email detection and extraction.
    /// </summary>
    internal static class EmailSuites
    {
        internal static TestSuiteDescriptor Detection()
        {
            return new SuiteBuilder("Documents.EmailDetection")
                .Case("Ole", "OLE files are told apart by their contents", () =>
                {
                    Check.Equal(DocumentTypeEnum.Msg, Detect(Fixtures.Msg()));
                    Check.Equal(DocumentTypeEnum.Doc, Detect(Fixtures.Ole("WordDocument")));
                    Check.Equal(DocumentTypeEnum.Xls, Detect(Fixtures.Ole("Workbook")));
                    Check.Equal(DocumentTypeEnum.Ppt, Detect(Fixtures.Ole("PowerPoint Document")));
                })
                .Case("Eml", "EML messages are detected", () =>
                {
                    Check.Equal(DocumentTypeEnum.Eml, Detect(Fixtures.Eml("x", null)));
                    Check.Equal(DocumentTypeEnum.Eml, Detect(Encoding.ASCII.GetBytes("From: a@b.c\nTo: d@e.f\nSubject: hi\nDate: Fri, 2 Jan 2026 10:00:00 +0000\n\nBody")));
                })
                .Case("NotEml", "Text that resembles a message is still text", () =>
                {
                    Check.Equal(DocumentTypeEnum.Text, Detect(Encoding.ASCII.GetBytes("Subject: things to do\r\n\r\nBuy milk.")));
                    Check.Equal(DocumentTypeEnum.Text, Detect(Encoding.ASCII.GetBytes("Dear Bob,\r\nFrom: me\r\nTo: you\r\n\r\nBye")));
                })
                .Build("Email type detection");
        }

        internal static TestSuiteDescriptor Messages()
        {
            return new SuiteBuilder("Documents.Email")
                .Case("Headers", "The first atom describes the message headers", () =>
                {
                    Atom header = Extract(Fixtures.Eml("Hello.", null))[0];
                    Check.Equal(AtomTypeEnum.Meta, header.Type);
                    Check.Equal(AtomOriginEnum.MessageHeader, header.Origin!.Value);
                    Check.Equal("Café plans", header.Title);
                    Check.Equal(new DateTime(2026, 1, 2, 8, 0, 0), header.Created!.Value);
                    foreach (string expected in new[] { "Subject: Café plans", "alice@example.com", "To: ", "bob@example.com", "Cc: carol@example.com", "Date: 2026-01-02T10:00:00+02:00", "Message-ID: m1@example.com", "In-Reply-To: m0@example.com", "References: ", "r1@example.com" })
                        Check.Contains(expected, header.Text);
                })
                .Case("PlainPreferred", "The plain text body is preferred to the HTML body", () =>
                    Check.Equal("Plain body.", Check.Single(Body(Extract(Fixtures.Eml("Plain body.", "<p>Html body.</p>")))).Text))
                .Case("HtmlFallback", "The HTML body is used when there is no plain text", () =>
                {
                    List<Atom> body = Body(OfficeContentSuites.Flatten(Extract(Fixtures.Eml(null, "<html><body><h1>News</h1><p>Html body.</p><ul><li>a</li></ul></body></html>"))));
                    Check.Contains("News|Html body.", String.Join("|", body.Select(a => a.Text)));
                    Check.True(body.Any(a => a.UnorderedList != null), "lists must be preserved");
                })
                .Case("Attachments", "Supported attachments are extracted beneath their own atom", () =>
                {
                    List<Atom> atoms = Extract(Fixtures.Eml("x", null,
                        "plan.docx", Convert.ToBase64String(Fixtures.Docx(true)),
                        "people.csv", Fixtures.Base64(SampleData.Csv),
                        "sheet.ods", Convert.ToBase64String(Fixtures.Ods())));
                    List<Atom> containers = Containers(atoms);
                    Check.Equal("plan.docx|people.csv|sheet.ods", String.Join("|", containers.Select(c => c.Title)));
                    Check.True(containers.All(c => c.Subtitle == null && c.Quarks.Count > 0), "all must be processed");
                    Check.True(containers[0].Quarks.Any(q => q.Origin == AtomOriginEnum.Comment && q.SourceName == "plan.docx"), "origins within attachments must be kept");
                    Check.True(containers[1].Quarks.All(q => q.Table != null), "CSV must be a table");
                    Check.True(containers[0].Quarks.All(q => q.ParentGUID == containers[0].GUID), "children must refer to their parent");
                })
                .Case("Flat", "Without hierarchy, attachment atoms follow their own atom", () =>
                {
                    List<Atom> atoms = Extract(Fixtures.Eml("x", null, "a.txt", Fixtures.Base64("Attached.")), new EmailProcessorSettings { BuildHierarchy = false });
                    Check.Equal("a.txt|Attached.", String.Join("|", atoms.Skip(2).Select(a => a.Text)));
                    Check.Equal("a.txt", atoms[3].SourceName);
                    Check.Equal("0|1|2|3", String.Join("|", atoms.Select(a => a.Position)));
                })
                .Case("BadAttachment", "A bad attachment does not fail the message", () =>
                {
                    byte[] damaged = Fixtures.Docx(false);
                    damaged = damaged.Take(damaged.Length / 2).ToArray();
                    byte[] deepHtml = Encoding.ASCII.GetBytes("<html><body>" + String.Concat(Enumerable.Repeat("<div>", 20000)) + "</body></html>");
                    List<Atom> containers = Containers(Extract(Fixtures.Eml("x", null,
                        "bad.docx", Convert.ToBase64String(damaged),
                        "bad.pdf", Fixtures.Base64("%PDF-1.4 nonsense"),
                        "deep.html", Convert.ToBase64String(deepHtml),
                        "data.bin", Convert.ToBase64String(new byte[] { 0, 1, 2, 3, 0, 255 }),
                        "good.txt", Fixtures.Base64("Good."))));
                    Check.Count(5, containers);
                    foreach (Atom container in containers.Take(4)) Check.StartsWith("Not processed: ", container.Subtitle, container.Title + " must state why it was not processed");
                    Check.Equal("Good.", Check.Single(containers[4].Quarks).Text);
                })
                .Case("Count", "The attachment count limit applies to the whole message", () =>
                {
                    byte[] inner = Fixtures.Eml("inner", null, "b.txt", Fixtures.Base64("b"));
                    List<Atom> containers = Containers(OfficeContentSuites.Flatten(Extract(
                        Fixtures.Eml("x", null, "in.eml", Convert.ToBase64String(inner), "c.txt", Fixtures.Base64("c")),
                        new EmailProcessorSettings { MaxAttachmentCount = 2 })));
                    Check.Null(containers.Single(c => c.Title == "b.txt").Subtitle);
                    Check.Contains("count limit", containers.Single(c => c.Title == "c.txt").Subtitle);
                })
                .Case("Depth", "Nested messages are followed only to the depth limit", () =>
                {
                    byte[] message = Fixtures.Eml("level 5", null);
                    for (int i = 4; i >= 0; i--) message = Fixtures.Eml("level " + i, null, "m" + (i + 1) + ".eml", Convert.ToBase64String(message));
                    List<Atom> atoms = OfficeContentSuites.Flatten(Extract(message));
                    Check.True(atoms.Any(a => a.Text == "level 3" && a.SourceName == "m1.eml/m2.eml/m3.eml"), "level 3 must be extracted");
                    Check.False(atoms.Any(a => a.Text == "level 4"), "level 4 must not be extracted");
                    Check.Contains("depth limit", atoms.Single(a => a.Title == "m4.eml").Subtitle);
                })
                .Case("Size", "The attachment size limit applies to the total", () =>
                {
                    string data = Fixtures.Base64(new string('a', 600));
                    List<Atom> containers = Containers(Extract(Fixtures.Eml("x", null, "a.txt", data, "b.txt", data), new EmailProcessorSettings { MaxAttachmentBytes = 1000 }));
                    Check.Null(containers[0].Subtitle);
                    Check.Contains("size limit", containers[1].Subtitle);
                })
                .Case("Bomb", "The decompressed size limit applies to the total of all attachments", () =>
                {
                    string data = Convert.ToBase64String(Fixtures.AddBomb(Fixtures.Docx(false), "word/media/a.bin", 600000));
                    List<Atom> containers = Containers(Extract(Fixtures.Eml("x", null, "a.docx", data, "b.docx", data), new EmailProcessorSettings { MaxArchiveBytes = 1000000 }));
                    Check.Null(containers[0].Subtitle);
                    Check.StartsWith("Not processed: ", containers[1].Subtitle);
                })
                .Case("Disabled", "Attachments can be listed without being processed", () =>
                {
                    Atom container = Check.Single(Containers(Extract(Fixtures.Eml("x", null, "a.txt", Fixtures.Base64("a")), new EmailProcessorSettings { IncludeAttachments = false })));
                    Check.Equal("a.txt", container.Title);
                    Check.Contains("disabled", container.Subtitle);
                })
                .Case("TraversalName", "An attachment name with a path does not write outside the working directory", () =>
                {
                    string target = Path.Combine(Path.GetTempPath(), "documentatom-traversal.txt");
                    Extract(Fixtures.Eml("x", null, "../../../../../../.." + target, Fixtures.Base64("a")));
                    Check.False(File.Exists(target), "the attachment name must not be used as a path");
                })
                .Case("Msg", "Outlook messages are extracted with recipients, attachments, and embedded messages", () =>
                {
                    List<Atom> atoms = Extract(Fixtures.Msg());
                    foreach (string expected in new[] { "Subject: Outlook plans", "From: Alice <alice@example.com>", "To: Bob <bob@example.com>", "Cc: Carol <carol@example.com>", "Date: 2026-01-02T08:00:00+00:00", "Message-ID: m1@example.com", "In-Reply-To: m0@example.com", "References: r1@example.com m0@example.com" })
                        Check.Contains(expected, atoms[0].Text);
                    Check.Equal("Hello from Outlook.", Body(atoms)[0].Text);
                    List<Atom> containers = Containers(atoms);
                    Check.Equal("Attached note.", Check.Single(containers[0].Quarks).Text);
                    Check.True(containers[1].Quarks.Any(q => q.Text == "Inner body."), "the embedded message must be extracted");
                })
                .Case("MsgDamaged", "Damaged Outlook messages fail with a clear exception or still extract", () =>
                {
                    byte[] message = Fixtures.Msg();
                    Random random = new Random(1);
                    for (int i = 0; i < 300; i++)
                    {
                        byte[] damaged = (byte[])message.Clone();
                        for (int j = 0; j < 8; j++) damaged[8 + random.Next(damaged.Length - 8)] = (byte)random.Next(256);
                        if (i % 3 == 0) damaged = damaged.Take(random.Next(8, damaged.Length)).ToArray();
                        try { Extract(damaged); }
                        catch (InvalidDataException) { }
                    }
                })
                .Case("NotEmail", "Data that is not a message is rejected", () =>
                    Check.Throws<InvalidDataException>(() => Extract(Fixtures.Ole("WordDocument"))))
                .Case("Settings", "Invalid limits are rejected", () =>
                {
                    Check.Throws<ArgumentOutOfRangeException>(() => new EmailProcessorSettings { MaxAttachmentDepth = -1 });
                    Check.Throws<ArgumentOutOfRangeException>(() => new EmailProcessorSettings { MaxAttachmentDepth = 11 });
                    Check.Throws<ArgumentOutOfRangeException>(() => new EmailProcessorSettings { MaxAttachmentCount = -1 });
                    Check.Throws<ArgumentOutOfRangeException>(() => new EmailProcessorSettings { MaxAttachmentBytes = -1 });
                })
                .Build("Email messages");
        }

        private static DocumentTypeEnum Detect(byte[] data)
        {
            using TypeDetector detector = new TypeDetector(Workspace.Root);
            return detector.Process(data).Type;
        }

        private static List<Atom> Extract(byte[] data, EmailProcessorSettings? settings = null)
        {
            using EmailProcessor p = new EmailProcessor(settings);
            return p.Extract(data).ToList();
        }

        private static List<Atom> Body(List<Atom> atoms)
        {
            return atoms.Where(a => a.Origin == AtomOriginEnum.Body).ToList();
        }

        private static List<Atom> Containers(List<Atom> atoms)
        {
            return atoms.Where(a => a.Origin == AtomOriginEnum.Attachment && a.Type == AtomTypeEnum.Meta).ToList();
        }
    }
}
