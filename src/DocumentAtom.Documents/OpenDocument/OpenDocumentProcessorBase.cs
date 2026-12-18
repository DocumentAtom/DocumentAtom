namespace DocumentAtom.Documents.OpenDocument
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Xml.Linq;
    using DocumentAtom.Core;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Core.Enums;
    using DocumentAtom.Documents.Image;

    /// <summary>
    /// Base class for the OpenDocument processors.  Do not use directly.
    /// </summary>
    public abstract class OpenDocumentProcessorBase : ProcessorBase
    {
        #region Private-Members

        private ImageProcessor? _ImageProcessor = null;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        private protected OpenDocumentProcessorBase(OpenDocumentProcessorSettings settings, ImageProcessorSettings? imageSettings)
        {
            Settings = settings;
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

            using (OpenDocumentPackage package = new OpenDocumentPackage(filename, Settings))
            {
                List<Atom> atoms = ReadAtoms(package);

                for (int i = 0; i < atoms.Count; i++)
                {
                    atoms[i].Position = i;

                    if (_ImageProcessor != null && atoms[i].Type == AtomTypeEnum.Binary)
                        atoms[i].Quarks = _ImageProcessor.Extract(atoms[i].Binary).ToList();
                }

                return ((OpenDocumentProcessorSettings)Settings).BuildHierarchy ? BuildHierarchy(atoms) : atoms;
            }
        }

        /// <summary>
        /// Retrieve metadata from a file.
        /// </summary>
        /// <param name="filename">Filename.</param>
        /// <returns>Property names and values, using the names in the file, such as title, creator, creation-date, and date.</returns>
        /// <exception cref="System.IO.InvalidDataException">Thrown when the file is malformed.</exception>
        public Dictionary<string, string> GetMetadata(string filename)
        {
            if (String.IsNullOrEmpty(filename)) throw new ArgumentNullException(nameof(filename));

            using (OpenDocumentPackage package = new OpenDocumentPackage(filename, Settings))
            {
                return package.ReadMetadata();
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

        private protected abstract List<Atom> ReadAtoms(OpenDocumentPackage package);

        private protected abstract List<Atom> BuildHierarchy(List<Atom> atoms);

        #endregion
    }
}
