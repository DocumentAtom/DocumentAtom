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
    /// Create atoms from OpenDocument text (.odt) documents.
    /// Headings, paragraphs, lists, tables, and images are returned in reading order, followed by footnotes, endnotes, and comments.
    /// </summary>
    public class OdtProcessor : OpenDocumentProcessorBase
    {
        #region Public-Members

        /// <summary>
        /// Odt processor settings.
        /// </summary>
        public new OdtProcessorSettings Settings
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

        private OdtProcessorSettings _Settings;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Create atoms from OpenDocument text (.odt) documents.
        /// </summary>
        /// <param name="settings">Processor settings.  If null, default settings are used.</param>
        /// <param name="imageSettings">Image processor settings.  If null, text is not extracted from images.</param>
        public OdtProcessor(OdtProcessorSettings? settings = null, ImageProcessorSettings? imageSettings = null)
            : base(settings ?? new OdtProcessorSettings(), imageSettings)
        {
            Header = "[Odt] ";
            _Settings = (OdtProcessorSettings)base.Settings;
        }

        #endregion

        #region Private-Methods

        private protected override List<Atom> ReadAtoms(OpenDocumentPackage package)
        {
            OpenDocumentContentReader reader = new OpenDocumentContentReader(package, _Settings.MaxTableCells);
            reader.ReadBlocks(package.ReadBody("text"));

            List<Atom> ret = new List<Atom>(reader.Atoms);
            if (_Settings.IncludeFootnotes) ret.AddRange(reader.Annotations.Where(a => a.Origin == AtomOriginEnum.Footnote));
            if (_Settings.IncludeEndnotes) ret.AddRange(reader.Annotations.Where(a => a.Origin == AtomOriginEnum.Endnote));
            if (_Settings.IncludeComments) ret.AddRange(reader.Annotations.Where(a => a.Origin == AtomOriginEnum.Comment));
            return ret;
        }

        private protected override List<Atom> BuildHierarchy(List<Atom> atoms)
        {
            // Notes and comments follow the body, so the last heading is not their parent
            List<Atom> ret = AtomHierarchy.ByHeading(atoms.Where(a => a.Origin == null).ToList());
            ret.AddRange(atoms.Where(a => a.Origin != null));
            return ret;
        }
        #endregion
    }
}
