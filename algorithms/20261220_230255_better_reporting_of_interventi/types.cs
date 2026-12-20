using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace InterventionReporting
{
    /// <summary>
    /// Immutable representation of an intervention description template.
    /// Placeholders are denoted by {PlaceholderName} where the name consists of
    /// one or more word characters (letters, digits or underscore).
    /// </summary>
    public sealed class InterventionTemplate
    {
        private static readonly Regex PlaceholderRegex = new(@"\{(?<name>\w+)\}", RegexOptions.Compiled);

        /// <summary>
        /// Original template text supplied by the user.
        /// </summary>
        public string TemplateText { get; }

        /// <summary>
        /// Set of distinct placeholder names found in <see cref="TemplateText"/>.
        /// </summary>
        public IReadOnlyCollection<string> Placeholders { get; }

        /// <summary>
        /// Constructs a template and extracts its placeholders.
        /// </summary>
        /// <param name="templateText">Raw template string.</param>
        /// <exception cref="ArgumentNullException">If <paramref name="templateText"/> is null.</exception>
        public InterventionTemplate(string templateText)
        {
            if (templateText is null)
                throw new ArgumentNullException(nameof(templateText));

            TemplateText = templateText;
            var matches = PlaceholderRegex.Matches(templateText);
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in matches)
                set.Add(m.Groups["name"].Value);
            Placeholders = new ReadOnlyCollection<string>(new List<string>(set));
        }

        /// <summary>
        /// Renders the template using the supplied values.
        /// </summary>
        /// <param name="values">Dictionary mapping placeholder names to replacement strings.</param>
        /// <returns>Fully rendered string.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when required placeholders are missing or when superfluous values are supplied.
        /// </exception>
        public string Render(IDictionary<string, string> values)
        {
            return TemplateEngine.Render(this, values);
        }
    }

    /// <summary>
    /// Result of a rendering operation. Not used directly in the public API
    /// (the API throws on error) but kept for potential future extensions.
    /// </summary>
    internal sealed class RenderResult
    {
        public string Output { get; }
        public bool Success { get; }
        public IReadOnlyCollection<string> MissingPlaceholders { get; }
        public IReadOnlyCollection<string> UnusedValues { get; }

        public RenderResult(string output, bool success,
            IReadOnlyCollection<string> missingPlaceholders,
            IReadOnlyCollection<string> unusedValues)
        {
            Output = output;
            Success = success;
            MissingPlaceholders = missingPlaceholders;
            UnusedValues = unusedValues;
        }
    }
}
