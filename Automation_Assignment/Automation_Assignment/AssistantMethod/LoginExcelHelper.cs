using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Automation_Assignment.Data;
using ClosedXML.Excel;

// <summary> If UserData file is availabe no need to trigger registration workflow again,
// it can be skipped and only run login test normally while safely handeling missing UserData file (then it Auto triggers registration to create a new image),
// empty/null rows in the sheets or incomplete data.  </summary>

namespace Automation_Assignment.AssistantMethod
{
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

    public static class LoginExcelHelper
    {
        private const string LoginTestCasesSheet = "LoginTestCases";
        private const string ValidCaseName = "ValidCustomerCredentials";
        private const string EntryIdPrefix = "LTC-";

        public static List<LoginTestCaseRecord> RefreshAndGetLoginTestCases(int validSelectionCount = 3)
        {
            if (validSelectionCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(validSelectionCount), "At least 1 valid credential must be selected.");
            }

            Directory.CreateDirectory(GlobalConstants.TestDataFolderPath);

            using XLWorkbook workbook = File.Exists(GlobalConstants.UsersDataExcelPath)
                ? new XLWorkbook(GlobalConstants.UsersDataExcelPath)
                : new XLWorkbook();

            IXLWorksheet loginInfoSheet = RegistrationExcelHelper.GetOrCreateLoginInfoSheet(workbook);
            List<LoginCredentialRecord> availableCredentials = ReadLoginInfoRows(loginInfoSheet);

            if (availableCredentials.Count == 0)
            {
                throw new InvalidOperationException("LoginInfo sheet has no valid users. Register and save users before building LoginTestCases.");
            }

            int takeCount = Math.Min(validSelectionCount, availableCredentials.Count);
            List<LoginCredentialRecord> selectedValidUsers = availableCredentials
                .OrderBy(_ => Random.Shared.Next())
                .Take(takeCount)
                .ToList();

            var selectedEmails = new HashSet<string>(
                selectedValidUsers.Select(u => u.Email),
                StringComparer.OrdinalIgnoreCase);

            // Update IsCurrentlyUsed flag in column 5 of LoginInfo sheet
            int infoLastRow = loginInfoSheet.LastRowUsed()?.RowNumber() ?? 1;
            for (int row = 2; row <= infoLastRow; row++)
            {
                string rowEmail = loginInfoSheet.Cell(row, 3).GetString().Trim();
                if (!string.IsNullOrWhiteSpace(rowEmail))
                {
                    loginInfoSheet.Cell(row, 5).Value = selectedEmails.Contains(rowEmail);
                }
            }

            IXLWorksheet testCasesSheet = GetOrCreateLoginTestCasesSheet(workbook);
            List<LoginTestCaseRecord> preservedNegativeCases = ReadExistingNegativeCases(
                testCasesSheet,
                selectedValidUsers[0].Email,
                selectedValidUsers[0].EntryId);

            // Clear existing rows in LoginTestCases (keep header row 1)
            int existingLastRow = testCasesSheet.LastRowUsed()?.RowNumber() ?? 1;
            if (existingLastRow >= 2)
            {
                testCasesSheet.Rows(2, existingLastRow).Delete();
            }

            int writeRow = 2;
            int entrySequence = 1;

            // Overwrite ValidCustomerCredentials with the selected valid users
            for (int i = 0; i < selectedValidUsers.Count; i++)
            {
                LoginCredentialRecord cred = selectedValidUsers[i];
                string entryId = $"{EntryIdPrefix}{entrySequence++:D2}";
                WriteTestCaseRow(
                    testCasesSheet,
                    writeRow++,
                    entryId,
                    cred.EntryId,
                    ValidCaseName,
                    cred.Email,
                    cred.Password,
                    "Success",
                    "PLACEHOLDER_EXPECTED_SUCCESS",
                    isCurrentlyUsed: true);
            }

            // Write negative & empty-field test cases (IsCurrentlyUsed = false)
            foreach (LoginTestCaseRecord neg in preservedNegativeCases)
            {
                string entryId = $"{EntryIdPrefix}{entrySequence++:D2}";
                WriteTestCaseRow(
                    testCasesSheet,
                    writeRow++,
                    entryId,
                    neg.SourceUserEntryId,
                    neg.CaseName,
                    neg.Email,
                    neg.Password,
                    neg.ExpectedResultType,
                    neg.ExpectedMessage,
                    isCurrentlyUsed: false);
            }

            loginInfoSheet.Columns().AdjustToContents();
            testCasesSheet.Columns().AdjustToContents();
            workbook.SaveAs(GlobalConstants.UsersDataExcelPath);

            List<LoginTestCaseRecord> result = ReadAllTestCaseRows(testCasesSheet);

            // Ensure SourceUserEntryId is populated even if a sheet cell was blank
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

        private static List<LoginCredentialRecord> ReadLoginInfoRows(IXLWorksheet sheet)
        {
            var list = new List<LoginCredentialRecord>();
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            for (int row = 2; row <= lastRow; row++)
            {
                string email = sheet.Cell(row, 3).GetString().Trim();
                if (string.IsNullOrWhiteSpace(email))
                {
                    continue;
                }

                list.Add(new LoginCredentialRecord
                {
                    EntryId = sheet.Cell(row, 1).GetString().Trim(),
                    UserName = sheet.Cell(row, 2).GetString().Trim(),
                    Email = email,
                    Password = sheet.Cell(row, 4).GetString().Trim(),
                    IsCurrentlyUsed = sheet.Cell(row, 5).DataType == XLDataType.Boolean
                        ? sheet.Cell(row, 5).GetBoolean()
                        : bool.TryParse(sheet.Cell(row, 5).GetString().Trim(), out bool b) && b
                });
            }

            return list;
        }

        private static List<LoginTestCaseRecord> ReadExistingNegativeCases(
            IXLWorksheet sheet,
            string activeValidEmail,
            string activeValidEntryId)
        {
            var negatives = new List<LoginTestCaseRecord>();
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            bool hasEntryIdColumn = string.Equals(
                sheet.Cell(1, 1).GetString().Trim(),
                "Entry_ID",
                StringComparison.OrdinalIgnoreCase);

            bool hasSourceCredColumn = hasEntryIdColumn && string.Equals(
                sheet.Cell(1, 2).GetString().Trim(),
                "SourceCredential_ID",
                StringComparison.OrdinalIgnoreCase);

            int caseNameCol = hasSourceCredColumn ? 3 : (hasEntryIdColumn ? 2 : 1);
            int emailCol = caseNameCol + 1;
            int passwordCol = caseNameCol + 2;
            int expectedTypeCol = caseNameCol + 3;
            int expectedMessageCol = caseNameCol + 4;

            for (int row = 2; row <= lastRow; row++)
            {
                string caseName = sheet.Cell(row, caseNameCol).GetString().Trim();
                if (string.IsNullOrWhiteSpace(caseName) ||
                    caseName.Equals(ValidCaseName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string email = sheet.Cell(row, emailCol).GetString();
                string password = sheet.Cell(row, passwordCol).GetString();
                string expectedType = sheet.Cell(row, expectedTypeCol).GetString().Trim();
                string expectedMessage = sheet.Cell(row, expectedMessageCol).GetString().Trim();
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
                    Email = "",
                    Password = "",
                    ExpectedResultType = "Error",
                    ExpectedMessage = "PLACEHOLDER_EXPECTED_EMPTY_FIELDS_ERROR",
                    IsCurrentlyUsed = false
                },
                new()
                {
                    SourceUserEntryId = activeValidEntryId,
                    CaseName = "ValidEmailEmptyPassword",
                    Email = activeValidEmail,
                    Password = "",
                    ExpectedResultType = "Error",
                    ExpectedMessage = "PLACEHOLDER_EXPECTED_EMPTY_PASSWORD_ERROR",
                    IsCurrentlyUsed = false
                },
                new()
                {
                    SourceUserEntryId = string.Empty,
                    CaseName = "EmptyEmailWithPassword",
                    Email = "",
                    Password = "SomePass@123",
                    ExpectedResultType = "Error",
                    ExpectedMessage = "PLACEHOLDER_EXPECTED_EMPTY_EMAIL_ERROR",
                    IsCurrentlyUsed = false
                }
            };
        }

        private static IXLWorksheet GetOrCreateLoginTestCasesSheet(XLWorkbook workbook)
        {
            if (workbook.Worksheets.TryGetWorksheet(LoginTestCasesSheet, out IXLWorksheet? existing))
            {
                EnsureLoginTestCasesHeaders(existing);
                return existing;
            }

            IXLWorksheet sheet = workbook.Worksheets.Add(LoginTestCasesSheet);
            EnsureLoginTestCasesHeaders(sheet);
            return sheet;
        }

        private static void EnsureLoginTestCasesHeaders(IXLWorksheet sheet)
        {
            sheet.Cell(1, 1).Value = "Entry_ID";
            sheet.Cell(1, 2).Value = "SourceCredential_ID";
            sheet.Cell(1, 3).Value = "CaseName";
            sheet.Cell(1, 4).Value = "Email";
            sheet.Cell(1, 5).Value = "Password";
            sheet.Cell(1, 6).Value = "ExpectedResultType";
            sheet.Cell(1, 7).Value = "ExpectedMessage";
            sheet.Cell(1, 8).Value = "IsCurrentlyUsed";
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
                string entryId = sheet.Cell(row, 1).GetString().Trim();
                string sourceCredentialId = sheet.Cell(row, 2).GetString().Trim();
                string caseName = sheet.Cell(row, 3).GetString().Trim();
                if (string.IsNullOrWhiteSpace(caseName))
                {
                    continue;
                }

                cases.Add(new LoginTestCaseRecord
                {
                    EntryId = entryId,
                    SourceUserEntryId = sourceCredentialId,
                    CaseName = caseName,
                    Email = sheet.Cell(row, 4).GetString(),
                    Password = sheet.Cell(row, 5).GetString(),
                    ExpectedResultType = sheet.Cell(row, 6).GetString().Trim(),
                    ExpectedMessage = sheet.Cell(row, 7).GetString().Trim(),
                    IsCurrentlyUsed = sheet.Cell(row, 8).DataType == XLDataType.Boolean
                        ? sheet.Cell(row, 8).GetBoolean()
                        : bool.TryParse(sheet.Cell(row, 8).GetString().Trim(), out bool b) && b
                });
            }

            return cases;
        }
    }
}