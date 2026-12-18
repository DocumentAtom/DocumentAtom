namespace DocumentAtom.Documents.Helpers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using DocumentAtom.Core.Atoms;
    using DocumentAtom.Text.Html;

    /// <summary>
    /// Extracts atoms from HTML that is embedded in another kind of document.
    /// </summary>
    internal static class HtmlContent
    {
        #region Private-Members

        private static readonly Regex _LineBreak = new Regex(@"<br\s*/?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Extract atoms.
        /// </summary>
        /// <param name="html">HTML.</param>
        /// <returns>Flat list of atoms in reading order.</returns>
        public static List<Atom> Extract(string html)
        {
            if (String.IsNullOrWhiteSpace(html)) return new List<Atom>();

            // The HTML processor joins the text on either side of a line break, which runs words together
            byte[] bytes = Encoding.UTF8.GetBytes(_LineBreak.Replace(html, "$0\n"));

            using (HtmlProcessor processor = new HtmlProcessor(new HtmlProcessorSettings { BuildHierarchy = false }))
            {
                return processor.Extract(bytes).ToList();
            }
        }

        #endregion
    }
}
