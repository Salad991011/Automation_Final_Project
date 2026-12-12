using System;
using System.Collections.Generic;
using System.Linq;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using ClosedXML.Excel;

namespace Automation_Assignment.AssistantMethod
{
    /// <summary>
    /// Represents a single positive or negative login test case row stored in the
    /// <c>LoginTestCases</c> worksheet of <c>UsersData.xlsx</c>.
    /// </summary>
    public class LoginTestCaseRecord
    {
        public string EntryId { get; set; } = string.Empty;
        public string SourceUserEntryId { get; set; } = string.Empty;
        public string CaseName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string ExpectedResultType { get; set; } = string.Empty;
        public string ExpectedMessage { get; set; } = string.Empty;
        public bool IsCurrentlyUsed { get; set; }
    }

    /// <summary>
    /// Domain assistant responsible for selecting random active customer credentials from
    /// <c>LoginInfo</c>, refreshing positive and negative cases in <c>LoginTestCases</c>,
    /// and updating active usage flags in <c>UsersData.xlsx</c>.
    /// </summary>
    public static class LoginAssistant
    {
        private const string LoginTestCasesSheet = "LoginTestCases";
        private const string ValidCaseName = "ValidCustomerCredentials";
        private const string EntryIdPrefix = "LTC-";

        private static readonly string[] LoginTestCasesHeaders =
        {
            "Entry_ID",
            "SourceCredential_ID",
            "CaseName",
            "Email",
            "Password",
            "ExpectedResultType",
            "ExpectedMessage",
            "IsCurrentlyUsed"
        };

        /// <summary>
        /// Picks up to <paramref name="validSelectionCount"/> random registered accounts from
        /// <c>LoginInfo</c>, marks them active (<c>IsCurrentlyUsed = true</c>), merges them with
        /// negative/boundary login scenarios in <c>LoginTestCases</c>, and returns the full suite.
        /// </summary>
        public static List<LoginTestCaseRecord> RefreshAndGetLoginTestCases(int validSelectionCount = 3)
        {
            if (validSelectionCount < 1)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(validSelectionCount),
                    "At least 1 valid credential must be selected.");
            }

            List<LoginCredentialRecord> availableCredentials = RegistrationAssistant.GetAllLoginCredentials();
            if (availableCredentials.Count == 0)
            {
                throw new InvalidOperationException(
                    "LoginInfo sheet has no valid users. Register and save users before building LoginTestCases.");
            }

            // Randomly select active customer accounts for this test run
            int takeCount = Math.Min(validSelectionCount, availableCredentials.Count);
            List<LoginCredentialRecord> selectedValidUsers = availableCredentials
                .OrderBy(_ => Random.Shared.Next())
                .Take(takeCount)
                .ToList();

            var selectedEmails = new HashSet<string>(
                selectedValidUsers.Select(u => u.Email),
                StringComparer.OrdinalIgnoreCase);

            using XLWorkbook workbook = ExcelWorkbookHelper.OpenOrCreateWorkbook(GlobalConstants.UsersDataExcelPath);
            IXLWorksheet loginInfoSheet = ExcelWorkbookHelper.GetOrCreateSheet(
                workbook,
                RegistrationAssistant.LoginInfoSheet,
                RegistrationAssistant.EnsureLoginInfoHeaders);

            // Sync IsCurrentlyUsed flags in LoginInfo (Column 5)
            int infoLastRow = loginInfoSheet.LastRowUsed()?.RowNumber() ?? 1;
            for (int row = 2; row <= infoLastRow; row++)
            {
                string rowEmail = loginInfoSheet.Cell(row, 3).GetString().Trim();
                if (!string.IsNullOrWhiteSpace(rowEmail))
                {
                    loginInfoSheet.Cell(row, 5).Value = selectedEmails.Contains(rowEmail);
                }
            }

            IXLWorksheet testCasesSheet = ExcelWorkbookHelper.GetOrCreateSheet(
                workbook,
                LoginTestCasesSheet,
                s => ExcelWorkbookHelper.ApplyHeaders(s, LoginTestCasesHeaders));

            List<LoginTestCaseRecord> negativeCases = ReadOrSeedNegativeCases(
                testCasesSheet,
                selectedValidUsers[0].Email,
                selectedValidUsers[0].EntryId);

            // Rebuild LoginTestCases cleanly with fresh positive cases followed by negative cases
            ExcelWorkbookHelper.ClearDataRows(testCasesSheet);

            int writeRow = 2;
            int entrySequence = 1;

            foreach (LoginCredentialRecord cred in selectedValidUsers)
            {
                WriteTestCaseRow(
                    testCasesSheet,
                    writeRow++,
                    $"{EntryIdPrefix}{entrySequence++:D2}",
                    cred.EntryId,
                    ValidCaseName,
                    cred.Email,
                    cred.Password,
                    "Success",
                    "PLACEHOLDER_EXPECTED_SUCCESS",
                    isCurrentlyUsed: true);
            }

            foreach (LoginTestCaseRecord neg in negativeCases)
            {
                WriteTestCaseRow(
                    testCasesSheet,
                    writeRow++,
                    $"{EntryIdPrefix}{entrySequence++:D2}",
                    neg.SourceUserEntryId,
                    neg.CaseName,
                    neg.Email,
                    neg.Password,
                    neg.ExpectedResultType,
                    neg.ExpectedMessage,
                    isCurrentlyUsed: false);
            }

            ExcelWorkbookHelper.SaveAndAutoFit(
                workbook,
                GlobalConstants.UsersDataExcelPath,
                loginInfoSheet,
                testCasesSheet);

            List<LoginTestCaseRecord> result = ReadAllTestCaseRows(testCasesSheet);

            // Backfill SourceUserEntryId when matching a known registered email
            var emailToUserId = availableCredentials
                .GroupBy(c => c.Email, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().EntryId, StringComparer.OrdinalIgnoreCase);

            foreach (LoginTestCaseRecord item in result)
            {
                if (string.IsNullOrWhiteSpace(item.SourceUserEntryId) &&
                    !string.IsNullOrWhiteSpace(item.Email) &&
                    emailToUserId.TryGetValue(item.Email.Trim(), out string? userEntryId))
                {
                    item.SourceUserEntryId = userEntryId;
                }
            }

            return result;
        }

        /// <summary>
        /// Preserves custom negative cases already defined in <c>LoginTestCases</c> (updating
        /// email-dependent negative rows to reference the current active user), or seeds default
        /// negative cases when the sheet is new.
        /// </summary>
        private static List<LoginTestCaseRecord> ReadOrSeedNegativeCases(
            IXLWorksheet sheet,
            string activeValidEmail,
            string activeValidEntryId)
        {
            var negatives = new List<LoginTestCaseRecord>();
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            for (int row = 2; row <= lastRow; row++)
            {
                string caseName = sheet.Cell(row, 3).GetString().Trim();
                if (string.IsNullOrWhiteSpace(caseName) ||
                    caseName.Equals(ValidCaseName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string email = sheet.Cell(row, 4).GetString();
                string password = sheet.Cell(row, 5).GetString();
                string expectedType = sheet.Cell(row, 6).GetString().Trim();
                string expectedMessage = sheet.Cell(row, 7).GetString().Trim();
                string sourceId = string.Empty;

                if (caseName.Equals("ValidEmailIncorrectPassword", StringComparison.OrdinalIgnoreCase) ||
                    caseName.Equals("ValidEmailEmptyPassword", StringComparison.OrdinalIgnoreCase))
                {
                    email = activeValidEmail;
                    sourceId = activeValidEntryId;
                }

                negatives.Add(new LoginTestCaseRecord
                {
                    SourceUserEntryId = sourceId,
                    CaseName = caseName,
                    Email = email,
                    Password = password,
                    ExpectedResultType = string.IsNullOrWhiteSpace(expectedType) ? "Error" : expectedType,
                    ExpectedMessage = expectedMessage,
                    IsCurrentlyUsed = false
                });
            }

            if (negatives.Count > 0)
            {
                return negatives;
            }

            return new List<LoginTestCaseRecord>
            {
                new()
                {
                    SourceUserEntryId = activeValidEntryId,
                    CaseName = "ValidEmailIncorrectPassword",
                    Email = activeValidEmail,
                    Password = "WrongPassword@123",
                    ExpectedResultType = "Error",
                    ExpectedMessage = "PLACEHOLDER_EXPECTED_INVALID_PASSWORD_ERROR",
                    IsCurrentlyUsed = false
                },
                new()
                {
                    SourceUserEntryId = string.Empty,
                    CaseName = "EmptyEmailAndPassword",
                    Email = string.Empty,
                    Password = string.Empty,
                    ExpectedResultType = "Error",
                    ExpectedMessage = "PLACEHOLDER_EXPECTED_EMPTY_FIELDS_ERROR",
                    IsCurrentlyUsed = false
                },
                new()
                {
                    SourceUserEntryId = activeValidEntryId,
                    CaseName = "ValidEmailEmptyPassword",
                    Email = activeValidEmail,
                    Password = string.Empty,
                    ExpectedResultType = "Error",
                    ExpectedMessage = "PLACEHOLDER_EXPECTED_EMPTY_PASSWORD_ERROR",
                    IsCurrentlyUsed = false
                },
                new()
                {
                    SourceUserEntryId = string.Empty,
                    CaseName = "EmptyEmailWithPassword",
                    Email = string.Empty,
                    Password = "SomePass@123",
                    ExpectedResultType = "Error",
                    ExpectedMessage = "PLACEHOLDER_EXPECTED_EMPTY_EMAIL_ERROR",
                    IsCurrentlyUsed = false
                }
            };
        }

        private static void WriteTestCaseRow(
            IXLWorksheet sheet,
            int row,
            string entryId,
            string sourceCredentialId,
            string caseName,
            string email,
            string password,
            string expectedResultType,
            string expectedMessage,
            bool isCurrentlyUsed)
        {
            sheet.Cell(row, 1).Value = entryId;
            sheet.Cell(row, 2).Value = sourceCredentialId;
            sheet.Cell(row, 3).Value = caseName;
            sheet.Cell(row, 4).Value = email;
            sheet.Cell(row, 5).Value = password;
            sheet.Cell(row, 6).Value = expectedResultType;
            sheet.Cell(row, 7).Value = expectedMessage;
            sheet.Cell(row, 8).Value = isCurrentlyUsed;
        }

        private static List<LoginTestCaseRecord> ReadAllTestCaseRows(IXLWorksheet sheet)
        {
            var cases = new List<LoginTestCaseRecord>();
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            for (int row = 2; row <= lastRow; row++)
            {
                string caseName = sheet.Cell(row, 3).GetString().Trim();
                if (string.IsNullOrWhiteSpace(caseName))
                {
                    continue;
                }

                cases.Add(new LoginTestCaseRecord
                {
                    EntryId = sheet.Cell(row, 1).GetString().Trim(),
                    SourceUserEntryId = sheet.Cell(row, 2).GetString().Trim(),
                    CaseName = caseName,
                    Email = sheet.Cell(row, 4).GetString(),
                    Password = sheet.Cell(row, 5).GetString(),
                    ExpectedResultType = sheet.Cell(row, 6).GetString().Trim(),
                    ExpectedMessage = sheet.Cell(row, 7).GetString().Trim(),
                    IsCurrentlyUsed = ParseBoolCell(sheet.Cell(row, 8))
                });
            }

            return cases;
        }

        private static bool ParseBoolCell(IXLCell cell) =>
            cell.DataType == XLDataType.Boolean
                ? cell.GetBoolean()
                : bool.TryParse(cell.GetString().Trim(), out bool parsed) && parsed;
    }
}