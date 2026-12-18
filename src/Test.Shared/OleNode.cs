namespace DocumentAtom.Testing.Shared
{
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// A storage or stream to be written to an OLE compound file.
    /// </summary>
    internal sealed class OleNode
    {
        internal string Name { get; }

        /// <summary>Stream data, or null for a storage.</summary>
        internal byte[]? Data { get; }

        internal List<OleNode> Children { get; } = new List<OleNode>();

        internal OleNode(string name, byte[]? data = null)
        {
            Name = name;
            Data = data;
        }

        /// <summary>Adds a Unicode string property in the form that Outlook uses.</summary>
        internal OleNode AddString(string id, string value)
        {
            return Add(new OleNode("__substg1.0_" + id + "001F", Encoding.Unicode.GetBytes(value)));
        }

        /// <summary>Adds a binary property in the form that Outlook uses.</summary>
        internal OleNode AddBinary(string id, byte[] value)
        {
            return Add(new OleNode("__substg1.0_" + id + "0102", value));
        }

        internal OleNode Add(OleNode child)
        {
            Children.Add(child);
            return this;
        }
    }
}
