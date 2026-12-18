namespace DocumentAtom.Documents.OpenDocument
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Xml.Linq;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Documents.Helpers;
    using DocumentAtom.Documents.Image;

    /// <summary>
    /// Create atoms from OpenDocument presentation (.odp) documents.
    /// Page numbers are slide numbers.  Speaker notes and comments follow the content of each slide.
    /// </summary>
    public class OdpProcessor : OpenDocumentProcessorBase
    {
        #region Public-Members

        /// <summary>
        /// Odp processor settings.
        /// </summary>
        public new OdpProcessorSettings Settings
        {
            get
            {
                return _Settings;
            }
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(Settings));
                _Settings = value;
                base.Settings = value;
            }
        }

        #endregion

        #region Private-Members

        private OdpProcessorSettings _Settings;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Create atoms from OpenDocument presentation (.odp) documents.
        /// </summary>
        /// <param name="settings">Processor settings.  If null, default settings are used.</param>
        /// <param name="imageSettings">Image processor settings.  If null, text is not extracted from images.</param>
        public OdpProcessor(OdpProcessorSettings? settings = null, ImageProcessorSettings? imageSettings = null)
            : base(settings ?? new OdpProcessorSettings(), imageSettings)
        {
            Header = "[Odp] ";
            _Settings = (OdpProcessorSettings)base.Settings;
        }

        #endregion

        #region Private-Methods

        private protected override List<Atom> ReadAtoms(OpenDocumentPackage package)
        {
            List<Atom> ret = new List<Atom>();
            int slideNumber = 1;

            foreach (XElement slide in package.ReadBody("presentation").Elements(OpenDocumentNames.Draw + "page"))
            {
                OpenDocumentContentReader reader = new OpenDocumentContentReader(package, _Settings.MaxTableCells) { PageNumber = slideNumber };

                foreach (XElement element in slide.Elements())
                {
                    string? role = GetRole(element);
                    if (element.Name == OpenDocumentNames.Presentation + "notes" || IsPageFurniture(role)) continue;

                    if (role == "title" || role == "subtitle")
                    {
                        string text = reader.ReadText(element.Element(OpenDocumentNames.Draw + "text-box") ?? element);
                        if (text.Length > 0) reader.AddAtom(role == "title" ? AtomFactory.FromTitle(text) : AtomFactory.FromSubtitle(text));
                        else reader.AddAtom(null);
                    }
                    else
                    {
                        // Wrapping the element lets comments, which are not drawings, be read in the same way
                        reader.ReadBlocks(new XElement("slide", element));
                    }
                }

                ret.AddRange(reader.Atoms);
                if (_Settings.IncludeSpeakerNotes) ret.AddRange(ReadNotes(package, slide, slideNumber));
                if (_Settings.IncludeComments) ret.AddRange(reader.Annotations.Where(a => a.Origin == AtomOriginEnum.Comment));
                slideNumber++;
            }

            return ret;
        }

        private protected override List<Atom> BuildHierarchy(List<Atom> atoms)
        {
            return AtomHierarchy.ByPage(atoms);
        }

        private List<Atom> ReadNotes(OpenDocumentPackage package, XElement slide, int slideNumber)
        {
            OpenDocumentContentReader reader = new OpenDocumentContentReader(package, _Settings.MaxTableCells) { PageNumber = slideNumber };

            foreach (XElement notes in slide.Elements(OpenDocumentNames.Presentation + "notes"))
            {
                foreach (XElement element in notes.Elements())
                {
                    if (!IsPageFurniture(GetRole(element))) reader.ReadBlocks(new XElement("notes", element));
                }
            }

            foreach (Atom atom in reader.Atoms) atom.Origin = AtomOriginEnum.Notes;
            return reader.Atoms;
        }

        private static string? GetRole(XElement element)
        {
            return element.Attribute(OpenDocumentNames.Presentation + "class")?.Value;
        }

        private static bool IsPageFurniture(string? role)
        {
            return role == "header" || role == "footer" || role == "date-time" || role == "page-number" || role == "page";
        }
        #endregion
    }
}
