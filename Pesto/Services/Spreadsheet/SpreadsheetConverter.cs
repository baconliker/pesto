using System;
using System.Globalization;
using System.IO;
using NPOI.SS.UserModel;

namespace ColinBaker.Pesto.Services.Spreadsheet
{
    class SpreadsheetConverter
    {
        public bool ConvertToCsv(string inputFilePath, string outputFilePath, string worksheetName)
        {
            bool worksheetFound = false;

            try
            {
                using (FileStream inputStream = new FileStream(inputFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    IWorkbook workbook = WorkbookFactory.Create(inputStream);
                    ISheet sheet = workbook.GetSheet(worksheetName);

                    if (sheet != null)
                    {
                        worksheetFound = true;

                        int maxUsedColumnIndex = GetMaxUsedColumnIndex(sheet);
                        int lastUsedRowIndex = sheet.LastRowNum;
                        IFormulaEvaluator evaluator = workbook.GetCreationHelper().CreateFormulaEvaluator();
                        DataFormatter formatter = new DataFormatter(CultureInfo.CurrentCulture);

                        using (FileStream outputStream = new FileStream(outputFilePath, FileMode.Create, FileAccess.Write))
                        {
                            using (StreamWriter writer = new StreamWriter(outputStream))
                            {
                                for (int rowIndex = 0; rowIndex <= lastUsedRowIndex; rowIndex++)
                                {
                                    IRow row = sheet.GetRow(rowIndex);

                                    if (row == null || IsBlank(row.GetCell(0)))
                                    {
                                        break;
                                    }

                                    if (rowIndex > 0)
                                    {
                                        writer.Write(Environment.NewLine);
                                    }

                                    for (int columnIndex = 0; columnIndex <= maxUsedColumnIndex; columnIndex++)
                                    {
                                        if (columnIndex > 0)
                                        {
                                            writer.Write(",");
                                        }

                                        writer.Write(EscapeCsvValue(FormatCell(row.GetCell(columnIndex), formatter, evaluator)));
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception(string.Format("Failed to convert spreadsheet to CSV from '{0}' worksheet '{1}' to '{2}' ({3}).", inputFilePath, worksheetName, outputFilePath, ex.Message), ex);
            }

            return worksheetFound;
        }

        /// <summary>Formats a cell as displayed in Excel, including UK built-in time formatting.</summary>
        private static string FormatCell(ICell cell, DataFormatter formatter, IFormulaEvaluator evaluator)
        {
            string value = formatter.FormatCellValue(cell, evaluator);
            if (CultureInfo.CurrentCulture.Name == "en-GB" && cell != null && cell.CellStyle.DataFormat == 21
                && value.Length == 7 && value[1] == ':' && value[4] == ':')
            {
                return "0" + value;
            }

            return value;
        }

        private static int GetMaxUsedColumnIndex(ISheet sheet)
        {
            IRow row = sheet.GetRow(0);
            if (row == null)
            {
                return -1;
            }

            for (int columnIndex = 0; columnIndex < row.LastCellNum; columnIndex++)
            {
                if (IsBlank(row.GetCell(columnIndex)))
                {
                    return columnIndex - 1;
                }
            }

            return row.LastCellNum - 1;
        }

        private static bool IsBlank(ICell cell)
        {
            return cell == null || cell.CellType == CellType.Blank;
        }

        private static string EscapeCsvValue(string value)
        {
            string escapedValue;

            if (value.Contains("\""))
            {
                escapedValue = value.Replace("\"", "\"\"");
                escapedValue = "\"" + escapedValue + "\"";
            }
            else
            {
                if (value.Contains(","))
                {
                    escapedValue = "\"" + value + "\"";
                }
                else
                {
                    escapedValue = value;
                }
            }

            return escapedValue;
        }
    }
}
