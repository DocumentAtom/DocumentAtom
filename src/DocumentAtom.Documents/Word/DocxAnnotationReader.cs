namespace DocumentAtom.Documents.Word
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Documents.Helpers;
    using DocumentFormat.OpenXml;
    using DocumentFormat.OpenXml.Packaging;
    using DocumentFormat.OpenXml.Wordprocessing;

    /// <summary>
    /// Reads comments, footnotes, and endnotes from Word documents.
    /// </summary>
    internal static class DocxAnnotationReader
    {
        #region Public-Methods

        /// <summary>
        /// Read comments, footnotes, and endnotes.
        /// </summary>
        /// <param name="main">Main document part.</param>
        /// <param name="settings">Settings.</param>
        /// <param name="anchors">Atoms already created from the document body, by the element from which each was created.</param>
        /// <returns>Footnotes, endnotes, then comments.</returns>
        public static List<Atom> Read(MainDocumentPart main, DocxProcessorSettings settings, Dictionary<OpenXmlElement, Atom> anchors)
        {
            List<Atom> ret = new List<Atom>();
            List<OpenXmlElement> sources = new List<OpenXmlElement>();

            OpenXmlElement? body = main.Document?.Body;
            if (body != null) sources.Add(body);

            if (settings.IncludeFootnotes && main.FootnotesPart?.Footnotes != null)
            {
                Dictionary<string, Paragraph> references = FindNoteReferences<FootnoteReference>(body);
                ret.AddRange(ReadNotes(main.FootnotesPart.Footnotes.Elements<Footnote>(), AtomOriginEnum.Footnote, references, anchors));
                sources.Add(main.FootnotesPart.Footnotes);
            }

            if (settings.IncludeEndnotes && main.EndnotesPart?.Endnotes != null)
            {
                Dictionary<string, Paragraph> references = FindNoteReferences<EndnoteReference>(body);
                ret.AddRange(ReadNotes(main.EndnotesPart.Endnotes.Elements<Endnote>(), AtomOriginEnum.Endnote, references, anchors));
                sources.Add(main.EndnotesPart.Endnotes);
            }

            if (settings.IncludeComments && main.WordprocessingCommentsPart?.Comments != null)
                ret.AddRange(ReadComments(main.WordprocessingCommentsPart.Comments, sources, anchors));

            return ret;
        }

        #endregion

        #region Private-Methods

        private static List<Atom> ReadNotes(
            IEnumerable<FootnoteEndnoteType> notes,
            AtomOriginEnum origin,
            Dictionary<string, Paragraph> references,
            Dictionary<OpenXmlElement, Atom> anchors)
        {
            List<Atom> ret = new List<Atom>();

            foreach (FootnoteEndnoteType note in notes)
            {
                // Word stores the rules drawn between the body and its notes as notes with a type
                string? type = note.Type?.InnerText;
                if (!String.IsNullOrEmpty(type) && type != "normal") continue;

                string text = GetBlockText(note);
                if (String.IsNullOrEmpty(text)) continue;

                Atom atom = AtomFactory.FromText(text, origin);

                if (note.Id?.InnerText != null && references.TryGetValue(note.Id.InnerText, out Paragraph? paragraph))
                {
                    atom.ReferenceGUID = FindAnchor(paragraph, anchors)?.GUID;
                    SetReferenceText(atom, GetParagraphText(paragraph));
                }

                anchors[note] = atom;
                ret.Add(atom);
            }

            return ret;
        }

        private static List<Atom> ReadComments(Comments comments, List<OpenXmlElement> sources, Dictionary<OpenXmlElement, Atom> anchors)
        {
            Dictionary<string, Atom> atoms = new Dictionary<string, Atom>();
            List<Atom> ret = new List<Atom>();

            foreach (Comment comment in comments.Elements<Comment>())
            {
                string text = GetBlockText(comment);
                if (String.IsNullOrEmpty(text)) continue;

                Atom atom = AtomFactory.FromText(text, AtomOriginEnum.Comment);
                if (!String.IsNullOrWhiteSpace(comment.Author?.Value)) atom.Author = comment.Author.Value;
                atom.Created = DocumentDate.Parse(comment.Date?.InnerText);

                ret.Add(atom);
                if (comment.Id?.Value != null) atoms.TryAdd(comment.Id.Value, atom);
            }

            if (atoms.Count == 0) return ret;

            // A single pass in document order collects the text between the start and end marker of every comment
            Dictionary<string, StringBuilder> open = new Dictionary<string, StringBuilder>();

            foreach (OpenXmlElement element in sources.SelectMany(s => s.Descendants()))
            {
                if (element is CommentRangeStart start && start.Id?.Value != null && atoms.TryGetValue(start.Id.Value, out Atom? startAtom))
                {
                    open.TryAdd(start.Id.Value, new StringBuilder());
                    if (startAtom.ReferenceGUID == null) startAtom.ReferenceGUID = FindAnchor(start, anchors)?.GUID;
                }
                else if (element is CommentRangeEnd end && end.Id?.Value != null && open.Remove(end.Id.Value, out StringBuilder? range))
                {
                    SetReferenceText(atoms[end.Id.Value], range.ToString().Trim());
                }
                else if (element is CommentReference reference && reference.Id?.Value != null && atoms.TryGetValue(reference.Id.Value, out Atom? atom))
                {
                    if (atom.ReferenceGUID == null) atom.ReferenceGUID = FindAnchor(reference, anchors)?.GUID;
                }
                else if (open.Count > 0)
                {
                    string text = element is Paragraph ? "\n" : GetInlineText(element);
                    if (text.Length == 0) continue;
                    foreach (StringBuilder sb in open.Values) sb.Append(text);
                }
            }

            return ret;
        }

        private static Dictionary<string, Paragraph> FindNoteReferences<T>(OpenXmlElement? body) where T : FootnoteEndnoteReferenceType
        {
            Dictionary<string, Paragraph> ret = new Dictionary<string, Paragraph>();
            if (body == null) return ret;

            foreach (T reference in body.Descendants<T>())
            {
                Paragraph? paragraph = reference.Ancestors<Paragraph>().FirstOrDefault();
                if (paragraph != null && reference.Id?.InnerText != null) ret.TryAdd(reference.Id.InnerText, paragraph);
            }

            return ret;
        }

        private static Atom? FindAnchor(OpenXmlElement element, Dictionary<OpenXmlElement, Atom> anchors)
        {
            for (OpenXmlElement? current = element; current != null; current = current.Parent)
            {
                if (anchors.TryGetValue(current, out Atom? atom)) return atom;
            }

            // Range markers can sit between blocks, in which case the range begins with the next block
            OpenXmlElement? next = element.NextSibling();
            while (next != null)
            {
                if (anchors.TryGetValue(next, out Atom? atom)) return atom;
                next = next.NextSibling();
            }

            return null;
        }

        private static void SetReferenceText(Atom atom, string text)
        {
            if (!String.IsNullOrEmpty(text)) atom.ReferenceText = text;
        }

        private static string GetBlockText(OpenXmlElement block)
        {
            return String.Join("\n", block.Descendants<Paragraph>().Select(GetParagraphText).Where(t => t.Length > 0));
        }

        private static string GetParagraphText(Paragraph paragraph)
        {
            StringBuilder sb = new StringBuilder();
            foreach (OpenXmlElement element in paragraph.Descendants()) sb.Append(GetInlineText(element));
            return sb.ToString().Trim();
        }

        private static string GetInlineText(OpenXmlElement element)
        {
            if (element is Text text) return text.Text;
            if (element is TabChar) return "\t";
            if (element is Break || element is CarriageReturn) return "\n";
            if (element is NoBreakHyphen) return "-";
            return String.Empty;
        }

        #endregion
    }
}
