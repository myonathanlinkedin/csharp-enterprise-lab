using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace InterventionReporting
{
    /// <summary>
    /// Core templating engine that performs placeholder substitution.
    /// </summary>
    internal static class TemplateEngine
    {
        // Same regex as in InterventionTemplate – kept internal for reuse.
        private static readonly Regex PlaceholderRegex = new(@"\{(?<name>\w+)\}", RegexOptions.Compiled);

        /// <summary>
        /// Renders a template with the supplied values.
        /// </summary>
        /// <param name="template">The parsed template.</param>
        /// <param name="values">Mapping from placeholder name to replacement text.</param>
        /// <returns>The rendered string.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown if any placeholder is missing or if any supplied value does not correspond to a placeholder.
        /// </exception>
        public static string Render(InterventionTemplate template, IDictionary<string, string> values)
        {
            if (template is null)
                throw new ArgumentNullException(nameof(template));
            if (values is null)
                throw new ArgumentNullException(nameof(values));

            // Detect missing placeholders.
            var missing = new List<string>();
            foreach (var placeholder in template.Placeholders)
            {
                if (!values.ContainsKey(placeholder))
                    missing.Add(placeholder);
            }

            // Detect unused values.
            var unused = new List<string>();
            foreach (var key in values.Keys)
            {
                if (!template.Placeholders.Contains(key))
                    unused.Add(key);
            }

            if (missing.Count > 0 || unused.Count > 0)
            {
                var sb = new StringBuilder("Template rendering failed.");
                if (missing.Count > 0)
                    sb.Append($" Missing: [{string.Join(", ", missing)}].");
                if (unused.Count > 0)
                    sb.Append($" Unused: [{string.Join(", ", unused)}].");
                throw new InvalidOperationException(sb.ToString());
            }

            // Perform substitution.
            string result = PlaceholderRegex.Replace(template.TemplateText, match =>
            {
                var name = match.Groups["name"].Value;
                // At this point we know the key exists.
                return values[name];
            });

            return result;
        }
    }
}
