namespace DocumentAtom.Documents.Helpers
{
    using System.Collections.Generic;
    using System.Linq;
    using DocumentAtom.Core.Atoms;

    /// <summary>
    /// Arranges flat lists of atoms into trees.
    /// </summary>
    internal static class AtomHierarchy
    {
        #region Public-Methods

        /// <summary>
        /// Nest atoms beneath the heading that precedes them.
        /// </summary>
        /// <param name="atoms">Atoms in reading order.</param>
        /// <returns>Root-level atoms.</returns>
        public static List<Atom> ByHeading(List<Atom> atoms)
        {
            List<Atom> roots = new List<Atom>();
            Stack<Atom> headings = new Stack<Atom>();

            foreach (Atom atom in atoms)
            {
                int? level = atom.HeaderLevel;
                if (level != null)
                {
                    while (headings.Count > 0 && headings.Peek().HeaderLevel >= level) headings.Pop();
                }

                if (headings.Count > 0) AddChild(headings.Peek(), atom);
                else roots.Add(atom);

                if (level != null) headings.Push(atom);
            }

            return roots;
        }

        /// <summary>
        /// Nest atoms beneath the first atom that has the same page number.
        /// </summary>
        /// <param name="atoms">Atoms in reading order.</param>
        /// <returns>Root-level atoms.</returns>
        public static List<Atom> ByPage(List<Atom> atoms)
        {
            List<Atom> roots = new List<Atom>();

            foreach (IGrouping<int?, Atom> page in atoms.GroupBy(a => a.PageNumber))
            {
                Atom parent = page.First();
                roots.Add(parent);
                foreach (Atom child in page.Skip(1)) AddChild(parent, child);
            }

            return roots;
        }

        /// <summary>
        /// Add a child atom.
        /// </summary>
        /// <param name="parent">Parent.</param>
        /// <param name="child">Child.</param>
        public static void AddChild(Atom parent, Atom child)
        {
            if (parent.Quarks == null) parent.Quarks = new List<Atom>();
            child.ParentGUID = parent.GUID;
            parent.Quarks.Add(child);
        }

        #endregion
    }
}
