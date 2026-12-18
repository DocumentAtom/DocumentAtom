namespace DocumentAtom.Testing.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Core.TypeDetection;
    using DocumentAtom.Documents.Epub;
    using DocumentAtom.Documents.OpenDocument;
    using DocumentAtom.Text.Html;
    using Touchstone.Core;

    /// <summary>
    /// Suites covering EPUB and OpenDocument extraction.
    /// </summary>
    internal static class OpenFormatSuites
    {
        internal static TestSuiteDescriptor Epub()
        {
            return new SuiteBuilder("Documents.Epub")
                .Case("ReadingOrder", "Content follows the spine rather than the order of the archive", () =>
                {
                    List<Atom> atoms = Extract(new EpubProcessor(new EpubProcessorSettings { BuildHierarchy = false }), Fixtures.Epub());
                    Check.Equal("One|Opening.|Part||Two|", String.Join("|", atoms.Select(a => a.Text)));
                    Check.Equal("1|1|1|1|2|2", String.Join("|", atoms.Select(a => a.PageNumber)));
                    Check.Equal("a,b", String.Join(",", atoms[3].UnorderedList));
                    Check.NotNull(atoms[5].Table);
                    Check.Equal(2, atoms[2].HeaderLevel!.Value);
                })
                .Case("Hierarchy", "Headings contain the content beneath them", () =>
                {
                    List<Atom> atoms = Extract(new EpubProcessor(), Fixtures.Epub());
                    Check.Equal("One|Two", String.Join("|", atoms.Select(a => a.Text)));
                    Check.Equal("Opening.|Part", String.Join("|", atoms[0].Quarks.Select(a => a.Text)));
                })
                .Case("Detect", "EPUB files are detected", () => Check.Equal(DocumentTypeEnum.Epub, Detect(Fixtures.Epub())))
                .Case("Traversal", "A path that leaves the archive does not read other files", () =>
                {
                    string secret = Workspace.WriteText("xhtml", "<html><body><p>SECRET</p></body></html>");
                    foreach (string href in new[] { "../../../../../../../../../.." + secret, "file://" + secret, secret })
                        Check.False(Extract(new EpubProcessor(), Fixtures.Epub(href)).Any(a => (a.Text ?? "").Contains("SECRET")), "must not read " + href);
                })
                .Case("Malformed", "Files without the required parts are rejected", () =>
                {
                    Check.Throws<InvalidDataException>(() => Extract(new EpubProcessor(), Fixtures.Zip("mimetype", "application/epub+zip")));
                    Check.Throws<InvalidDataException>(() => Extract(new EpubProcessor(), Fixtures.Zip("mimetype", "application/epub+zip", "META-INF/container.xml", "<container>")));
                    Check.Throws<InvalidDataException>(() => Extract(new EpubProcessor(), Encoding.ASCII.GetBytes("not a zip file")));
                    Check.Throws<InvalidDataException>(() => Extract(new EpubProcessor(), Fixtures.Epub().Take(400).ToArray()));
                })
                .Case("Bomb", "An EPUB that exceeds the decompressed size limit is rejected", () =>
                    Check.Throws<InvalidDataException>(() => Extract(
                        new EpubProcessor(new EpubProcessorSettings { MaxArchiveBytes = 100000 }),
                        Fixtures.Zip("mimetype", "application/epub+zip", "META-INF/container.xml", new string(' ', 200000)))))
                .Case("DeepHtml", "HTML nested too deeply is rejected rather than exhausting the stack", () =>
                    Check.Throws<InvalidDataException>(() => Extract(new HtmlProcessor(), Encoding.ASCII.GetBytes("<html><body>" + String.Concat(Enumerable.Repeat("<div>", 50000))))))
                .Build("EPUB");
        }

        internal static TestSuiteDescriptor OpenDocument()
        {
            return new SuiteBuilder("Documents.OpenDocument")
                .Case("Detect", "OpenDocument files are told apart", () =>
                {
                    Check.Equal(DocumentTypeEnum.Odt, Detect(Fixtures.Odt()));
                    Check.Equal(DocumentTypeEnum.Ods, Detect(Fixtures.Ods()));
                    Check.Equal(DocumentTypeEnum.Odp, Detect(Fixtures.Odp()));
                })
                .Case("Odt", "Text documents keep headings, lists, tables, and reading order", () =>
                {
                    List<Atom> atoms = Extract(new OdtProcessor(new OdtProcessorSettings { BuildHierarchy = false }), Fixtures.Odt());
                    List<Atom> body = atoms.Where(a => a.Origin == null || a.Origin == AtomOriginEnum.Body).ToList();
                    Check.Equal("Text,Text,Text,List,List,Table,Text", String.Join(",", body.Select(a => a.Type)));
                    Check.Equal(1, body[0].HeaderLevel!.Value);
                    Check.Equal("Intro  text.", body[1].Text);
                    Check.Equal(2, body[2].HeaderLevel!.Value);
                    Check.Equal("one,two", String.Join(",", body[3].OrderedList));
                    Check.Equal("dot", String.Join(",", body[4].UnorderedList));
                    Check.Equal("Name,Age", String.Join(",", body[5].Table.Columns.Select(c => c.Name)));
                    Check.Equal("Last.", body[6].Text);
                })
                .Case("OdtAnnotations", "Text documents return footnotes and comments", () =>
                {
                    List<Atom> atoms = Extract(new OdtProcessor(new OdtProcessorSettings { BuildHierarchy = false }), Fixtures.Odt());
                    Atom footnote = atoms.Single(a => a.Origin == AtomOriginEnum.Footnote);
                    Atom comment = atoms.Single(a => a.Origin == AtomOriginEnum.Comment);
                    Check.Equal("A footnote.", footnote.Text);
                    Check.Equal("Intro  text.", footnote.ReferenceText);
                    Check.Equal("A comment.", comment.Text);
                    Check.Equal("Bob", comment.Author);
                    Check.Equal("Intro  text.", atoms.Single(a => a.GUID == comment.ReferenceGUID).Text);

                    atoms = Extract(new OdtProcessor(new OdtProcessorSettings { IncludeComments = false, IncludeFootnotes = false }), Fixtures.Odt());
                    Check.False(OfficeContentSuites.Flatten(atoms).Any(a => a.Origin == AtomOriginEnum.Footnote || a.Origin == AtomOriginEnum.Comment));
                })
                .Case("Ods", "Spreadsheets return a table for each sheet, with its name", () =>
                {
                    List<Atom> atoms = Extract(new OdsProcessor(new OdsProcessorSettings { BuildHierarchy = false }), Fixtures.Ods());
                    Check.Equal("People|Other", String.Join("|", atoms.Select(a => a.SheetName)));
                    Check.Equal("A1:B2|A1:C1", String.Join("|", atoms.Select(a => a.CellIdentifier)));
                    Check.Equal("1|2", String.Join("|", atoms.Select(a => a.PageNumber)));
                })
                .Case("OdsRepeat", "Repeated cells cannot be used to exhaust memory", () =>
                {
                    string cell = Fixtures.OdsCell("x", "table:number-columns-repeated=\"16384\"");
                    byte[] data = Fixtures.Odf("spreadsheet", "<table:table table:name=\"S\"><table:table-row table:number-rows-repeated=\"1048576\">" + cell + "</table:table-row></table:table>");
                    Check.Throws<InvalidDataException>(() => Extract(new OdsProcessor(), data));
                    string sheet = "<table:table table:name=\"S\"><table:table-row>" + Fixtures.OdsCell("x", "table:number-columns-repeated=\"60\"") + "</table:table-row></table:table>";
                    Check.Throws<InvalidDataException>(() => Extract(new OdsProcessor(new OdsProcessorSettings { MaxTableCells = 100 }), Fixtures.Odf("spreadsheet", sheet + sheet)));
                })
                .Case("Odp", "Presentations return slide numbers and notes", () =>
                {
                    List<Atom> atoms = Extract(new OdpProcessor(new OdpProcessorSettings { BuildHierarchy = false }), Fixtures.Odp());
                    Atom note = Check.Single(atoms.Where(a => a.Origin == AtomOriginEnum.Notes));
                    Check.Equal("Say hello.", note.Text);
                    Check.Equal(1, note.PageNumber!.Value);
                    Check.Equal("First slide|Second slide", String.Join("|", atoms.Where(a => a.Title != null).Select(a => a.Title)));
                    Check.Equal(2, atoms.Last().PageNumber!.Value);
                    Check.False(Extract(new OdpProcessor(new OdpProcessorSettings { IncludeSpeakerNotes = false }), Fixtures.Odp()).SelectMany(a => OfficeContentSuites.Flatten(new[] { a })).Any(a => a.Origin == AtomOriginEnum.Notes));
                })
                .Case("Xxe", "External entities are not resolved and entity expansion is not performed", () =>
                {
                    string secret = Workspace.WriteText("txt", "SECRET");
                    byte[] external = Fixtures.Odf("text", "<text:p>a&x;</text:p>", "", "<!DOCTYPE d [<!ENTITY x SYSTEM \"file://" + secret + "\">]>");
                    byte[] laughs = Fixtures.Odf("text", "<text:p>&b;</text:p>", "", "<!DOCTYPE d [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;\">]>");
                    foreach (byte[] data in new[] { external, laughs })
                        Check.Throws<InvalidDataException>(() => Extract(new OdtProcessor(), data));
                })
                .Case("Malformed", "Damaged files are rejected", () =>
                {
                    Check.Throws<InvalidDataException>(() => Extract(new OdtProcessor(), Fixtures.Zip("mimetype", "application/vnd.oasis.opendocument.text")));
                    Check.Throws<InvalidDataException>(() => Extract(new OdtProcessor(), Fixtures.Zip("mimetype", "application/vnd.oasis.opendocument.text", "content.xml", "<a>")));
                    Check.Throws<InvalidDataException>(() => Extract(new OdsProcessor(), Fixtures.Ods().Take(300).ToArray()));
                    string nested = String.Concat(Enumerable.Repeat("<text:section>", 5000)) + String.Concat(Enumerable.Repeat("</text:section>", 5000));
                    Check.Throws<InvalidDataException>(() => Extract(new OdtProcessor(), Fixtures.Odf("text", nested)));
                })
                .Case("Empty", "Documents without content return no atoms", () =>
                {
                    Check.Empty(Extract(new OdtProcessor(), Fixtures.Odf("text", "")));
                    Check.Empty(Extract(new OdsProcessor(), Fixtures.Odf("spreadsheet", "<table:table table:name=\"S\"/>")));
                    Check.Empty(Extract(new OdpProcessor(), Fixtures.Odf("presentation", "<draw:page/>")));
                })
                .Build("OpenDocument");
        }

        private static List<Atom> Extract(ProcessorBase processor, byte[] data)
        {
            using (processor) return processor.Extract(data).ToList();
        }

        private static DocumentTypeEnum Detect(byte[] data)
        {
            using TypeDetector detector = new TypeDetector(Workspace.Root);
            return detector.Process(data).Type;
        }
    }
}
