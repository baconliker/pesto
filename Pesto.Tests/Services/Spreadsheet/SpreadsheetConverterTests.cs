using System;
using System.Globalization;
using System.IO;
using System.Threading;
using ColinBaker.Pesto.Services.Spreadsheet;
using Microsoft.VisualBasic.FileIO;
using NPOI.SS.UserModel;
using NUnit.Framework;

namespace ColinBaker.Pesto.Tests.Services.Spreadsheet
{
    [TestFixture]
    class SpreadsheetConverterTests
    {
        private static readonly string m_fixturePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Services\Spreadsheet");

        /// <summary>Verifies that the converter can be constructed.</summary>
        [Test]
        public void Create()
        {
            Assert.IsNotNull(new SpreadsheetConverter());
        }

        /// <summary>Verifies the workbook's literal values, display formats and CSV quoting.</summary>
        [Test]
        [SetCulture("en-GB")]
        public void ConvertValues()
        {
            CheckRow("Values", new string[]
            {
                "123.46", "123.5", "123", "13:14:15", "09:36", "00:12.3", "00:12.35", "12%", "", "Comma, test", "09:48.3",
                "28/11/2025", "1,234.50", "09:47:57", "10:35:55", "0.0123", "-12.3", "1.25", "0.75", "20"
            });
        }

        /// <summary>Verifies displayed formula results for arithmetic, flight time and scoring.</summary>
        [Test]
        [SetCulture("en-GB")]
        public void ConvertFormulas()
        {
            CheckRow("Formulas", new string[]
            {
                "223.46", "223.5", "223", "23.46", "23.5", "23", "246.91", "246.9", "247", "61.73", "61.7", "62",
                "31", "123.46", "123.50", "123.00", "250", "150", "350", "250", "306.95", "250", "0", "11.67", "00:47:58",
                "0.80", "0.07", "14.59", "0.00", "1000", "0.0150", "1.5", "275", "411", "686", "602", "1000"
            });
        }

        /// <summary>Checks decimal separators for the active culture, including quoted CSV fields.</summary>
        [TestCase("en-GB", "123.46")]
        [TestCase("de-DE", "123,46")]
        public void ConvertUsingCurrentCulture(string culture, string expected)
        {
            CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                CheckConversion(Path.Combine(m_fixturePath, "DataTypes.xlsx"), "Values", actual =>
                {
                    actual.ReadFields();
                    Assert.AreEqual(expected, actual.ReadFields()[0]);
                });
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previousCulture;
            }
        }

        /// <summary>Changes a cross-sheet input while leaving the cached formula result stale.</summary>
        [Test]
        [SetCulture("en-GB")]
        public void RecalculateAfterInputChanges()
        {
            string workbookPath = Path.GetTempFileName();
            try
            {
                using (FileStream input = File.OpenRead(Path.Combine(m_fixturePath, "DataTypes.xlsx")))
                using (IWorkbook workbook = WorkbookFactory.Create(input))
                using (FileStream output = File.Create(workbookPath))
                {
                    workbook.GetSheet("Values").GetRow(1).GetCell(0).SetCellValue(124.25);
                    workbook.Write(output);
                }

                CheckConversion(workbookPath, "Formulas", actual =>
                {
                    actual.ReadFields();
                    string[] fields = actual.ReadFields();
                    Assert.AreEqual("224.25", fields[0], "Addition");
                    Assert.AreEqual("24.25", fields[3], "Subtraction");
                    Assert.AreEqual("248.50", fields[6], "Multiplication");
                });
            }
            finally
            {
                File.Delete(workbookPath);
            }
        }

        /// <summary>Checks each field against its expected display value.</summary>
        private static void CheckRow(string worksheet, string[] expected)
        {
            CheckConversion(Path.Combine(m_fixturePath, "DataTypes.xlsx"), worksheet, actual =>
            {
                string[] headers = actual.ReadFields();
                string[] fields = actual.ReadFields();
                Assert.AreEqual(expected.Length, headers.Length, "Header column count");
                Assert.AreEqual(expected.Length, fields.Length, "Data column count");
                for (int column = 0; column < expected.Length; column++)
                {
                    Assert.AreEqual(expected[column], fields[column], headers[column]);
                }
                Assert.IsTrue(actual.EndOfData);
            });
        }

        /// <summary>Converts a worksheet and checks its output before deleting the temporary CSV.</summary>
        private static void CheckConversion(string workbookPath, string worksheet, Action<TextFieldParser> check)
        {
            string outputPath = Path.GetTempFileName();
            try
            {
                Assert.IsTrue(new SpreadsheetConverter().ConvertToCsv(workbookPath, outputPath, worksheet), "Missing worksheet {0}", worksheet);
                using (TextFieldParser actual = OpenCsv(outputPath))
                {
                    check(actual);
                }
            }
            finally
            {
                File.Delete(outputPath);
            }
        }

        /// <summary>Parses CSV fields while preserving significant whitespace.</summary>
        private static TextFieldParser OpenCsv(string path)
        {
            return new TextFieldParser(path) { Delimiters = new string[] { "," }, TrimWhiteSpace = false };
        }
    }
}
