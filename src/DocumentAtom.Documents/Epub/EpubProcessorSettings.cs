namespace DocumentAtom.Documents.Epub
{
    using DocumentAtom.Core;

    /// <summary>
    /// Settings for EPUB processor.
    /// </summary>
    public class EpubProcessorSettings : ProcessorSettingsBase
    {
        #region Public-Members

        /// <summary>
        /// Enable or disable hierarchical structure building.
        /// When true, the atoms within each content document are organized in a tree structure based on headings.
        /// When false, atoms are returned as a flat list.
        /// Default is true.
        /// </summary>
        public bool BuildHierarchy { get; set; } = true;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Settings for EPUB processor.
        /// </summary>
        public EpubProcessorSettings()
        {

        }

        #endregion
    }
}
