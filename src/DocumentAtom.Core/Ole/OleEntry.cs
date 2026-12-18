namespace DocumentAtom.Core.Ole
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Storage or stream within an OLE compound file.
    /// </summary>
    internal sealed class OleEntry
    {
        #region Public-Members

        /// <summary>
        /// Entry name.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// True if the entry is a storage, that is, a container of other entries.
        /// </summary>
        public bool IsStorage { get; set; } = false;

        /// <summary>
        /// First sector of the stream.
        /// </summary>
        public uint StartSector { get; set; } = 0;

        /// <summary>
        /// Stream length in bytes.
        /// </summary>
        public long Size { get; set; } = 0;

        /// <summary>
        /// Entries within a storage.
        /// </summary>
        public List<OleEntry> Children { get; } = new List<OleEntry>();

        #endregion

        #region Public-Methods

        /// <summary>
        /// Find a direct child by name.  Names are not case sensitive.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Entry, or null if no such entry exists.</returns>
        public OleEntry? Find(string name)
        {
            return Children.FirstOrDefault(c => String.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        #endregion
    }
}
