namespace DocumentAtom.Documents.Ocr
{
    using System;
    using System.IO;
    using System.Text.RegularExpressions;
    using Tesseract;

    /// <summary>
    /// Creates Tesseract engines after verifying that the requested languages are installed.
    /// </summary>
    internal static class TesseractEngineFactory
    {
        #region Private-Members

        // Names such as "eng", "chi_sim", and "script/Latin".  Excluding ".." and rooted paths keeps lookups inside the data directory.
        private static readonly Regex _LanguagePattern = new Regex(@"^[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]+)*(/[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]+)*)*\z", RegexOptions.CultureInvariant);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create an engine.
        /// </summary>
        /// <param name="dataDirectory">Tesseract data directory.</param>
        /// <param name="language">Language, or several languages separated by a plus sign.</param>
        /// <returns>Engine.</returns>
        public static TesseractEngine Create(string dataDirectory, string language)
        {
            Validate(dataDirectory, language);

            TesseractEngine engine = new TesseractEngine(dataDirectory, language, EngineMode.Default);
            engine.SetVariable("debug_file", "/dev/null");
            engine.SetVariable("quiet_mode", "1");
            return engine;
        }

        /// <summary>
        /// Verify that languages are well formed and installed.
        /// </summary>
        /// <param name="dataDirectory">Tesseract data directory.</param>
        /// <param name="language">Language, or several languages separated by a plus sign.</param>
        /// <exception cref="ArgumentException">Thrown when a language name is malformed.</exception>
        /// <exception cref="DirectoryNotFoundException">Thrown when the data directory does not exist.</exception>
        /// <exception cref="FileNotFoundException">Thrown when a language file does not exist.</exception>
        public static void Validate(string dataDirectory, string language)
        {
            if (String.IsNullOrEmpty(dataDirectory)) throw new ArgumentNullException(nameof(dataDirectory));
            if (String.IsNullOrEmpty(language)) throw new ArgumentNullException(nameof(language));

            string[] names = language.Split('+');
            foreach (string name in names)
            {
                if (!_LanguagePattern.IsMatch(name))
                    throw new ArgumentException("The Tesseract language '" + language + "' is not valid.  Use a name such as 'eng', or several separated by a plus sign such as 'eng+deu'.", nameof(language));
            }

            string directory = Path.GetFullPath(dataDirectory);
            if (!Directory.Exists(directory)) throw new DirectoryNotFoundException("The specified tessdata directory does not exist.");

            foreach (string name in names)
            {
                string file = name + ".traineddata";
                if (!File.Exists(Path.Join(directory, file)))
                    throw new FileNotFoundException("The specified language file " + file + " does not exist in the specified tessdata directory.", file);
            }
        }

        #endregion
    }
}
