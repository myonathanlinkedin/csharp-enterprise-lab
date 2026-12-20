using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace InterventionReporting
{
    internal static class Assert
    {
        public static void AreEqual<T>(T expected, T actual, string message = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                Fail($"Assert.AreEqual failed. Expected: {expected}, Actual: {actual}. {message}");
        }

        public static void IsTrue(bool condition, string message = "")
        {
            if (!condition)
                Fail($"Assert.IsTrue failed. {message}");
        }

        public static void Throws<TException>(Action action, string message = "") where TException : Exception
        {
            try
            {
                action();
                Fail($"Assert.Throws failed. Expected exception of type {typeof(TException).Name} was not thrown. {message}");
            }
            catch (TException)
            {
                // Expected path.
            }
            catch (Exception ex)
            {
                Fail($"Assert.Throws failed. Expected {typeof(TException).Name} but got {ex.GetType().Name}. {message}");
            }
        }

        private static void Fail(string message)
        {
            // Using Debug.Fail ensures the process terminates in test harnesses.
            Debug.Fail(message);
            throw new InvalidOperationException(message);
        }
    }

    internal static class Tests
    {
        public static void RunAll()
        {
            SimpleReplacement();
            RepeatedPlaceholder();
            NoPlaceholders();
            MissingPlaceholderThrows();
            UnusedValueThrows();
            CaseSensitivity();
            LargeNumberOfPlaceholders();
        }

        private static void SimpleReplacement()
        {
            var tmpl = new InterventionTemplate("Apply {dose} mg of {drug} daily.");
            var values = new Dictionary<string, string>
            {
                ["dose"] = "50",
                ["drug"] = "Aspirin"
            };
            var output = tmpl.Render(values);
            Assert.AreEqual("Apply 50 mg of Aspirin daily.", output, nameof(SimpleReplacement));
        }

        private static void RepeatedPlaceholder()
        {
            var tmpl = new InterventionTemplate("{name} reported that {name} felt better.");
            var values = new Dictionary<string, string>
            {
                ["name"] = "Alice"
            };
            var output = tmpl.Render(values);
            Assert.AreEqual("Alice reported that Alice felt better.", output, nameof(RepeatedPlaceholder));
        }

        private static void NoPlaceholders()
        {
            var tmpl = new InterventionTemplate("Standard protocol applied.");
            var values = new Dictionary<string, string>();
            var output = tmpl.Render(values);
            Assert.AreEqual("Standard protocol applied.", output, nameof(NoPlaceholders));
        }

        private static void MissingPlaceholderThrows()
        {
            var tmpl = new InterventionTemplate("Dose: {dose} mg, Drug: {drug}");
            var values = new Dictionary<string, string>
            {
                ["dose"] = "25"
                // "drug" missing
            };
            Assert.Throws<InvalidOperationException>(() => tmpl.Render(values), nameof(MissingPlaceholderThrows));
        }

        private static void UnusedValueThrows()
        {
            var tmpl = new InterventionTemplate("Only {single} placeholder.");
            var values = new Dictionary<string, string>
            {
                ["single"] = "value",
                ["extra"] = "should not be here"
            };
            Assert.Throws<InvalidOperationException>(() => tmpl.Render(values), nameof(UnusedValueThrows));
        }

        private static void CaseSensitivity()
        {
            var tmpl = new InterventionTemplate("{Var} vs {var}");
            var values = new Dictionary<string, string>
            {
                ["Var"] = "Upper",
                ["var"] = "lower"
            };
            var output = tmpl.Render(values);
            Assert.AreEqual("Upper vs lower", output, nameof(CaseSensitivity));
        }

        private static void LargeNumberOfPlaceholders()
        {
            // Build a template with 100 distinct placeholders.
            var sb = new System.Text.StringBuilder();
            var values = new Dictionary<string, string>();
            for (int i = 0; i < 100; i++)
            {
                sb.Append($"{{p{i}}} ");
                values[$"p{i}"] = i.ToString();
            }
            var tmpl = new InterventionTemplate(sb.ToString().TrimEnd());
            var output = tmpl.Render(values);
            var expected = string.Join(" ", System.Linq.Enumerable.Range(0, 100));
            Assert.AreEqual(expected, output, nameof(LargeNumberOfPlaceholders));
        }
    }

    internal class Program
    {
        private static void Main()
        {
            // Run unit tests. Any failure will abort via Debug.Fail.
            Tests.RunAll();

            // Demo usage.
            var demoTemplate = new InterventionTemplate(
                "Intervention: {interventionName}\n" +
                "Date: {date}\n" +
                "Performed by: {practitioner}\n" +
                "Notes: {notes}");

            var demoValues = new Dictionary<string, string>
            {
                ["interventionName"] = "Cognitive Behavioral Therapy",
                ["date"] = DateTime.Today.ToString("yyyy-MM-dd"),
                ["practitioner"] = "Dr. Smith",
                ["notes"] = "Patient responded positively."
            };

            string report = demoTemplate.Render(demoValues);
            Console.WriteLine("=== Generated Intervention Report ===");
            Console.WriteLine(report);
        }
    }
}
