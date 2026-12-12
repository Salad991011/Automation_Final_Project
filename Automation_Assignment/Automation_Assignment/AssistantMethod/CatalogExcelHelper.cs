using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using Automation_Assignment.TestMethods;
using ClosedXML.Excel;

namespace Automation_Assignment.AssistantMethod
{
    public class SearchKeywordRecord
    {
        public string EntryId { get; set; } = string.Empty;
        public string ActorCredentialId { get; set; } = string.Empty;
        public string ActorEmail { get; set; } = string.Empty;
        public string ActorPassword { get; set; } = string.Empty;
        public string CaseType { get; set; } = string.Empty;
        public string Keyword { get; set; } = string.Empty;
        public string ExpectedResultType { get; set; } = "Found";
        public string ExpectedNote { get; set; } = string.Empty;
    }

    public static class CatalogExcelHelper
    {
        private static readonly string[] SearchHeaders =
        {
            "Entry_ID",
            "ActorCredential_ID",
            "ActorEmail",
            "ActorPassword",
            "CaseType",
            "SearchKeyword",
            "ExpectedResultType",
            "ExpectedNote"
        };

        public static List<SearchKeywordRecord> GenerateAndGetSearchKeywords(
            int randomProductCount = 3,
            IEnumerable<string>? liveCatalogTitles = null)
        {
            if (randomProductCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(randomProductCount), "At least 1 catalog product must be selected.");
            }

            List<LoginCredentialRecord> activeUsers = EnsureAndGetActiveUsers();

            List<string> candidatePool = (liveCatalogTitles ?? GlobalConstants.EduShopCatalogProducts)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (candidatePool.Count == 0)
            {
                candidatePool = GlobalConstants.EduShopCatalogProducts.ToList();
            }

            List<(string CaseType, string Keyword, string ExpectedResultType, string Note)> specs =
                BuildSearchTestSpecs(candidatePool, randomProductCount);

            var records = new List<SearchKeywordRecord>(specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                LoginCredentialRecord actor = activeUsers[i % activeUsers.Count];
                var spec = specs[i];

                records.Add(new SearchKeywordRecord
                {
                    EntryId = $"{GlobalConstants.SearchEntryIdPrefix}{i + 1:D2}",
                    ActorCredentialId = actor.EntryId,
                    ActorEmail = actor.Email,
                    ActorPassword = actor.Password,
                    CaseType = spec.CaseType,
                    Keyword = spec.Keyword,
                    ExpectedResultType = spec.ExpectedResultType,
                    ExpectedNote = spec.Note
                });
            }

            WriteRowsToSheet(
                GlobalConstants.CatalogDataExcelPath,
                GlobalConstants.SearchKeywordsSheetName,
                SearchHeaders,
                records,
                WriteSearchKeywordRow);

            return ReadAllSearchKeywords();
        }

        public static List<SearchKeywordRecord> ReadAllSearchKeywords()
        {
            return ReadRowsFromSheet(
                GlobalConstants.CatalogDataExcelPath,
                GlobalConstants.SearchKeywordsSheetName,
                ReadSearchKeywordRow);
        }

        internal static List<LoginCredentialRecord> EnsureAndGetActiveUsers()
        {
            List<LoginCredentialRecord> existingUsers = TryReadUsersFromLoginInfo();

            if (existingUsers.Count > 0)
            {
                List<LoginCredentialRecord> active = existingUsers.Where(u => u.IsCurrentlyUsed).ToList();
                return active.Count > 0 ? active : existingUsers;
            }

            new RegistrationTests().SEL02_RegisterCustomersFromRegisteredUsersSheet();
            LoginExcelHelper.RefreshAndGetLoginTestCases(validSelectionCount: 3);

            List<LoginCredentialRecord> seededUsers = TryReadUsersFromLoginInfo();
            List<LoginCredentialRecord> seededActive = seededUsers.Where(u => u.IsCurrentlyUsed).ToList();
            return seededActive.Count > 0 ? seededActive : seededUsers;
        }

        internal static void WriteRowsToSheet<T>(
            string workbookPath,
            string sheetName,
            IReadOnlyList<string> headers,
            IReadOnlyList<T> records,
            Action<IXLWorksheet, int, T> writeRow)
        {
            using XLWorkbook workbook = ExcelWorkbookHelper.OpenOrCreateWorkbook(workbookPath);
            IXLWorksheet sheet = ExcelWorkbookHelper.GetOrCreateSheet(
                workbook,
                sheetName,
                s => ApplyHeaders(s, headers));

            ExcelWorkbookHelper.ClearDataRows(sheet);

            for (int i = 0; i < records.Count; i++)
            {
                writeRow(sheet, i + 2, records[i]);
            }

            ExcelWorkbookHelper.SaveAndAutoFit(workbook, workbookPath, sheet);
        }

        internal static List<T> ReadRowsFromSheet<T>(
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

        private static List<(string CaseType, string Keyword, string ExpectedResultType, string Note)> BuildSearchTestSpecs(
            IReadOnlyList<string> candidatePool,
            int randomProductCount)
        {
            var specs = new List<(string CaseType, string Keyword, string ExpectedResultType, string Note)>();

            // 1. Random live catalog products (dynamically normalized against unsafe characters like ")
            int takeCount = Math.Min(randomProductCount, candidatePool.Count);
            List<string> randomProducts = candidatePool
                .OrderBy(_ => Random.Shared.Next())
                .Take(takeCount)
                .ToList();

            foreach (string rawProduct in randomProducts)
            {
                string searchableKeyword = GlobalConstants.NormalizeSearchTerm(rawProduct);
                specs.Add((
                    "ValidCatalogProduct",
                    searchableKeyword,
                    "Found",
                    $"Live catalog match for '{rawProduct}'"));
            }

            // 2. Dynamically detect catalog items with quote/unsafe characters for raw vs. normalized boundary testing
            string? unsafeCharProduct = candidatePool
                .FirstOrDefault(p => p.IndexOfAny(GlobalConstants.SearchUnsafeCharacters) >= 0);

            if (!string.IsNullOrWhiteSpace(unsafeCharProduct))
            {
                specs.Add((
                    "RawQuoteCharacterBoundary",
                    unsafeCharProduct,
                    "Found",
                    $"Raw special-character product search for '{unsafeCharProduct}'"));

                specs.Add((
                    "NormalizedQuoteProduct",
                    GlobalConstants.NormalizeSearchTerm(unsafeCharProduct),
                    "Found",
                    $"Normalized search without unsafe characters for '{unsafeCharProduct}'"));
            }

            // 3. Dynamically detect catalog items with colon punctuation
            string? colonProduct = candidatePool
                .FirstOrDefault(p => p.Contains(':'));

            if (!string.IsNullOrWhiteSpace(colonProduct))
            {
                specs.Add((
                    "ColonPunctuationBoundary",
                    GlobalConstants.NormalizeSearchTerm(colonProduct),
                    "Found",
                    $"Punctuation boundary match for '{colonProduct}'"));
            }

            // 4. Dynamic case-insensitive & partial substring cases derived from live catalog products
            string sampleProduct = GlobalConstants.NormalizeSearchTerm(randomProducts[0]);
            specs.Add((
                "CaseInsensitiveSearch",
                sampleProduct.ToLowerInvariant(),
                "Found",
                $"Lowercase query for '{sampleProduct}'"));

            string partialToken = sampleProduct
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .OrderByDescending(w => w.Length)
                .FirstOrDefault() ?? sampleProduct;

            specs.Add((
                "PartialSubstringSearch",
                partialToken,
                "Found",
                $"Partial token '{partialToken}' extracted from '{sampleProduct}'"));

            // 5. Negative, whitespace, injection, and dynamic buffer-overflow boundary cases
            specs.Add(("NonExistentProduct", "QuantumHoverboard999", "Empty", "Unknown product keyword should return 0 products"));
            specs.Add(("WhitespaceOnlyQuery", "   ", "AllOrSafe", "Whitespace-only search must keep UI intact without crashing"));
            specs.Add(("SpecialCharactersInjectionProbe", "' OR 1=1 -- <script>alert(1)</script>", "Empty", "Special/HTML/SQL characters must safely return 0 results"));
            specs.Add((
                "BufferOverflowLongPayload",
                new string('A', GlobalConstants.MaxSafeSearchQueryLength * 2),
                "Empty",
                $"Oversized ({GlobalConstants.MaxSafeSearchQueryLength * 2}-char) payload must not crash UI or backend"));

            return specs;
        }

        private static void ApplyHeaders(IXLWorksheet sheet, IReadOnlyList<string> headers)
        {
            for (int col = 0; col < headers.Count; col++)
            {
                sheet.Cell(1, col + 1).Value = headers[col];
            }
        }

        private static void WriteSearchKeywordRow(IXLWorksheet sheet, int row, SearchKeywordRecord record)
        {
            sheet.Cell(row, 1).Value = record.EntryId;
            sheet.Cell(row, 2).Value = record.ActorCredentialId;
            sheet.Cell(row, 3).Value = record.ActorEmail;
            sheet.Cell(row, 4).Value = record.ActorPassword;
            sheet.Cell(row, 5).Value = record.CaseType;
            sheet.Cell(row, 6).Value = record.Keyword;
            sheet.Cell(row, 7).Value = record.ExpectedResultType;
            sheet.Cell(row, 8).Value = record.ExpectedNote;
        }

        private static SearchKeywordRecord? ReadSearchKeywordRow(IXLWorksheet sheet, int row)
        {
            string entryId = sheet.Cell(row, 1).GetString().Trim();
            string caseType = sheet.Cell(row, 5).GetString().Trim();
            string keyword = sheet.Cell(row, 6).GetString();

            if (string.IsNullOrWhiteSpace(entryId) && string.IsNullOrWhiteSpace(caseType))
            {
                return null;
            }

            return new SearchKeywordRecord
            {
                EntryId = entryId,
                ActorCredentialId = sheet.Cell(row, 2).GetString().Trim(),
                ActorEmail = sheet.Cell(row, 3).GetString().Trim(),
                ActorPassword = sheet.Cell(row, 4).GetString().Trim(),
                CaseType = caseType,
                Keyword = keyword,
                ExpectedResultType = sheet.Cell(row, 7).GetString().Trim(),
                ExpectedNote = sheet.Cell(row, 8).GetString().Trim()
            };
        }

        private static List<LoginCredentialRecord> TryReadUsersFromLoginInfo()
        {
            if (!File.Exists(GlobalConstants.UsersDataExcelPath))
            {
                return new List<LoginCredentialRecord>();
            }

            try
            {
                return RegistrationExcelHelper.GetAllLoginCredentials()
                    .Where(c => !string.IsNullOrWhiteSpace(c.Email) && !string.IsNullOrWhiteSpace(c.Password))
                    .ToList();
            }
            catch
            {
                return new List<LoginCredentialRecord>();
            }
        }
    }
}