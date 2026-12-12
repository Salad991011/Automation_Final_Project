using System;
using System.Collections.Generic;
using System.IO;
using ClosedXML.Excel;

namespace Automation_Assignment.Helpers
{
    /// <summary>
    /// Centralizes ClosedXML workbook lifecycle management and generic row-mapping helpers
    /// so domain assistants and audit utilities never duplicate Excel file plumbing.
    /// </summary>
    public static class ExcelWorkbookHelper
    {
        /// <summary>
        /// Opens an existing Excel workbook at <paramref name="filePath"/> or creates a new one,
        /// ensuring the parent directory exists beforehand.
        /// </summary>
        public static XLWorkbook OpenOrCreateWorkbook(string filePath)
        {
            string? directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            return File.Exists(filePath)
                ? new XLWorkbook(filePath)
                : new XLWorkbook();
        }

        /// <summary>
        /// Retrieves an existing worksheet by name or creates a new one, applying
        /// <paramref name="ensureHeaders"/> to guarantee header consistency.
        /// </summary>
        public static IXLWorksheet GetOrCreateSheet(
            XLWorkbook workbook,
            string sheetName,
            Action<IXLWorksheet> ensureHeaders)
        {
            if (workbook.Worksheets.TryGetWorksheet(sheetName, out IXLWorksheet? existing))
            {
                ensureHeaders(existing);
                return existing;
            }

            IXLWorksheet created = workbook.Worksheets.Add(sheetName);
            ensureHeaders(created);
            return created;
        }

        /// <summary>
        /// Writes column headers across Row 1 of the specified worksheet.
        /// </summary>
        public static void ApplyHeaders(IXLWorksheet sheet, IReadOnlyList<string> headers)
        {
            for (int col = 0; col < headers.Count; col++)
            {
                sheet.Cell(1, col + 1).Value = headers[col];
            }
        }

        /// <summary>
        /// Deletes all data rows from Row 2 onward while preserving Row 1 headers.
        /// </summary>
        public static void ClearDataRows(IXLWorksheet sheet)
        {
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
            if (lastRow >= 2)
            {
                sheet.Rows(2, lastRow).Delete();
            }
        }

        /// <summary>
        /// Auto-fits column widths on the specified sheets and saves the workbook to disk.
        /// </summary>
        public static void SaveAndAutoFit(XLWorkbook workbook, string filePath, params IXLWorksheet[] sheets)
        {
            foreach (IXLWorksheet sheet in sheets)
            {
                sheet.Columns().AdjustToContents();
            }

            workbook.SaveAs(filePath);
        }

        /// <summary>
        /// Replaces all data rows in <paramref name="sheetName"/> with <paramref name="records"/>,
        /// applying <paramref name="headers"/> and auto-fitting columns before saving.
        /// </summary>
        public static void WriteRowsToSheet<T>(
            string workbookPath,
            string sheetName,
            IReadOnlyList<string> headers,
            IReadOnlyList<T> records,
            Action<IXLWorksheet, int, T> writeRow)
        {
            using XLWorkbook workbook = OpenOrCreateWorkbook(workbookPath);
            IXLWorksheet sheet = GetOrCreateSheet(
                workbook,
                sheetName,
                s => ApplyHeaders(s, headers));

            ClearDataRows(sheet);

            for (int i = 0; i < records.Count; i++)
            {
                writeRow(sheet, i + 2, records[i]);
            }

            SaveAndAutoFit(workbook, workbookPath, sheet);
        }

        /// <summary>
        /// Reads and maps every non-null data row (Row 2 onward) from <paramref name="sheetName"/>.
        /// </summary>
        public static List<T> ReadRowsFromSheet<T>(
            string workbookPath,
            string sheetName,
            Func<IXLWorksheet, int, T?> mapRow) where T : class
        {
            if (!File.Exists(workbookPath))
            {
                throw new FileNotFoundException("Excel workbook was not found.", workbookPath);
            }

            using var workbook = new XLWorkbook(workbookPath);
            if (!workbook.Worksheets.TryGetWorksheet(sheetName, out IXLWorksheet? sheet))
            {
                throw new InvalidOperationException($"Worksheet '{sheetName}' does not exist.");
            }

            var results = new List<T>();
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            for (int row = 2; row <= lastRow; row++)
            {
                T? mapped = mapRow(sheet, row);
                if (mapped != null)
                {
                    results.Add(mapped);
                }
            }

            return results;
        }
    }
}