namespace DocumentAtom.Documents.Epub
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Documents.Helpers;
    using DocumentAtom.Documents.Image;

    /// <summary>
    /// Create atoms from EPUB publications.
    /// Content documents are processed in reading order, and the page number of each atom is the one-based position of its
    /// content document in that order.  Images follow the content and have no page number.
    /// </summary>
    public class EpubProcessor : ProcessorBase
    {
        #region Public-Members

        /// <summary>
        /// EPUB processor settings.
        /// </summary>
        public new EpubProcessorSettings Settings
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

        private EpubProcessorSettings _Settings;
        private ImageProcessor? _ImageProcessor = null;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Create atoms from EPUB publications.
        /// </summary>
        /// <param name="settings">Processor settings.  If null, default settings are used.</param>
        /// <param name="imageSettings">Image processor settings.  If null, text is not extracted from images.</param>
        public EpubProcessor(EpubProcessorSettings? settings = null, ImageProcessorSettings? imageSettings = null)
        {
            Header = "[Epub] ";

            _Settings = settings ?? new EpubProcessorSettings();
            base.Settings = _Settings;

            if (imageSettings != null) _ImageProcessor = new ImageProcessor(imageSettings);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Extract atoms from a file.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <returns>Atoms.</returns>
        /// <exception cref="System.IO.InvalidDataException">Thrown when the file is malformed, encrypted, or exceeds a limit.</exception>
        public override IEnumerable<Atom> Extract(string filename)
        {
            if (String.IsNullOrEmpty(filename)) throw new ArgumentNullException(nameof(filename));

            List<Atom> ret = new List<Atom>();
            int position = 0;

            using (EpubPackage package = new EpubPackage(filename, _Settings))
            {
                for (int i = 0; i < package.ContentDocuments.Count; i++)
                {
                    string? html = package.ReadText(package.ContentDocuments[i]);
                    if (html == null) continue;

                    List<Atom> atoms = HtmlContent.Extract(html);
                    foreach (Atom atom in atoms)
                    {
                        atom.PageNumber = i + 1;
                        atom.Position = position++;
                    }

                    ret.AddRange(_Settings.BuildHierarchy ? AtomHierarchy.ByHeading(atoms) : atoms);
                }

                foreach (string name in package.Images)
                {
                    byte[]? data = package.ReadImage(name);
                    if (data == null) continue;

                    Atom atom = AtomFactory.FromBinary(data);
                    atom.Position = position++;
                    if (_ImageProcessor != null) atom.Quarks = _ImageProcessor.Extract(data).ToList();
                    ret.Add(atom);
                }
            }

            return ret;
        }

        /// <summary>
        /// Retrieve metadata from a file.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <returns>Property names and values, using the names in the file, such as title, creator, language, and dcterms:modified.</returns>
        /// <exception cref="System.IO.InvalidDataException">Thrown when the file is malformed.</exception>
        public Dictionary<string, string> GetMetadata(string filename)
        {
            if (String.IsNullOrEmpty(filename)) throw new ArgumentNullException(nameof(filename));

            using (EpubPackage package = new EpubPackage(filename, _Settings))
            {
                return package.Metadata;
            }
        }

        #endregion

        #region Private-Methods

        /// <summary>
        /// Dispose.
        /// </summary>
        /// <param name="disposing">Disposing.</param>
        protected override void Dispose(bool disposing)
        {
            if (!_Disposed)
            {
                if (disposing)
                {
                    _ImageProcessor?.Dispose();
                    _ImageProcessor = null;
                }

                _Disposed = true;
            }

            base.Dispose(disposing);
        }

        #endregion
    }
}
