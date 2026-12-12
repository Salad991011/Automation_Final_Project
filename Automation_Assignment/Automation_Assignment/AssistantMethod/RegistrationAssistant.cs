using System;
using System.Collections.Generic;
using System.Linq;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using ClosedXML.Excel;

namespace Automation_Assignment.AssistantMethod
{
    /// <summary>
    /// Represents a candidate user record generated or loaded for SEL-02 registration testing.
    /// </summary>
    public class RegistrationUserRecord
    {
        public string EntryId { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;

        public string FullName => $"{FirstName} {LastName}".Trim();
    }

    /// <summary>
    /// Represents a persisted customer account credential stored in <c>UsersData.xlsx</c>
    /// and reused by SEL-01 login and downstream catalog/cart suites.
    /// </summary>
    public class LoginCredentialRecord
    {
        public string EntryId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public bool IsCurrentlyUsed { get; set; }
    }

    /// <summary>
    /// Domain assistant responsible for generating unique registration test accounts,
    /// persisting verified customer credentials into <c>UsersData.xlsx</c>, and reading
    /// stored user records for downstream test suites.
    /// </summary>
    public static class RegistrationAssistant
    {
        public const int MaxUsersPerRun = 3;
        internal const string RegisteredUsersSheet = "RegisteredUsers";
        internal const string LoginInfoSheet = "LoginInfo";
        private const string EntryIdPrefix = "REG-";

        private static readonly string[] RegisteredUsersHeaders =
        {
            "Entry_ID", "First Name", "Last Name", "Email address", "Password", "Confirm Password"
        };

        internal static readonly string[] LoginInfoHeaders =
        {
            "Entry_ID", "User_Name", "Email", "Password", "IsCurrentlyUsed"
        };

        /// <summary>
        /// Generates up to <see cref="MaxUsersPerRun"/> unique synthetic user accounts,
        /// appends them to the <c>RegisteredUsers</c> sheet in <c>UsersData.xlsx</c>,
        /// and returns the newly generated records.
        /// </summary>
        public static List<RegistrationUserRecord> GenerateAndSaveUniqueUsers(
            int count = MaxUsersPerRun,
            string firstNamePrefix = "Student",
            string lastName = "Tester")
        {
            if (count < 1 || count > MaxUsersPerRun)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(count),
                    $"User count must be between 1 and {MaxUsersPerRun}.");
            }

            using XLWorkbook workbook = ExcelWorkbookHelper.OpenOrCreateWorkbook(GlobalConstants.UsersDataExcelPath);
            IXLWorksheet sheet = ExcelWorkbookHelper.GetOrCreateSheet(
                workbook,
                RegisteredUsersSheet,
                s => ExcelWorkbookHelper.ApplyHeaders(s, RegisteredUsersHeaders));

            int nextSequence = GetNextPrefixedSequence(sheet, columnIndex: 1, EntryIdPrefix);
            int nextStudentIndex = GetNextPrefixedSequence(sheet, columnIndex: 2, firstNamePrefix);
            int nextRow = (sheet.LastRowUsed()?.RowNumber() ?? 1) + 1;

            var generatedUsers = new List<RegistrationUserRecord>(count);

            for (int i = 0; i < count; i++)
            {
                int currentNumber = nextStudentIndex + i;
                string uniqueSuffix = $"{DateTime.UtcNow:yyyyMMddHHmmss}_{currentNumber}_{Guid.NewGuid():N}"[..24];
                string password = $"EduShop@{DateTime.UtcNow:HHmmss}{currentNumber}";

                var user = new RegistrationUserRecord
                {
                    EntryId = $"{EntryIdPrefix}{nextSequence + i:D2}",
                    FirstName = $"{firstNamePrefix}{currentNumber}",
                    LastName = lastName,
                    Email = $"student_{uniqueSuffix}@university.edu",
                    Password = password,
                    ConfirmPassword = password
                };

                sheet.Cell(nextRow, 1).Value = user.EntryId;
                sheet.Cell(nextRow, 2).Value = user.FirstName;
                sheet.Cell(nextRow, 3).Value = user.LastName;
                sheet.Cell(nextRow, 4).Value = user.Email;
                sheet.Cell(nextRow, 5).Value = user.Password;
                sheet.Cell(nextRow, 6).Value = user.ConfirmPassword;

                generatedUsers.Add(user);
                nextRow++;
            }

            ExcelWorkbookHelper.SaveAndAutoFit(workbook, GlobalConstants.UsersDataExcelPath, sheet);
            return generatedUsers;
        }

        /// <summary>
        /// Appends a single verified user account into the <c>LoginInfo</c> worksheet.
        /// </summary>
        public static void SaveVerifiedLoginInfo(RegistrationUserRecord user)
        {
            ArgumentNullException.ThrowIfNull(user);
            SaveVerifiedLoginInfos(new[] { user });
        }

        /// <summary>
        /// Appends verified user accounts into the <c>LoginInfo</c> worksheet so subsequent
        /// login and catalog suites can reuse active customer accounts.
        /// </summary>
        public static void SaveVerifiedLoginInfos(IEnumerable<RegistrationUserRecord> users)
        {
            ArgumentNullException.ThrowIfNull(users);

            List<RegistrationUserRecord> userList = users.ToList();
            if (userList.Count == 0)
            {
                return;
            }

            using XLWorkbook workbook = ExcelWorkbookHelper.OpenOrCreateWorkbook(GlobalConstants.UsersDataExcelPath);
            IXLWorksheet sheet = ExcelWorkbookHelper.GetOrCreateSheet(
                workbook,
                LoginInfoSheet,
                EnsureLoginInfoHeaders);

            int nextRow = (sheet.LastRowUsed()?.RowNumber() ?? 1) + 1;
            int fallbackSequence = GetNextPrefixedSequence(sheet, columnIndex: 1, EntryIdPrefix);

            foreach (RegistrationUserRecord user in userList)
            {
                string entryId = string.IsNullOrWhiteSpace(user.EntryId)
                    ? $"{EntryIdPrefix}{fallbackSequence++:D2}"
                    : user.EntryId.Trim();

                sheet.Cell(nextRow, 1).Value = entryId;
                sheet.Cell(nextRow, 2).Value = user.FullName;
                sheet.Cell(nextRow, 3).Value = user.Email;
                sheet.Cell(nextRow, 4).Value = user.Password;
                sheet.Cell(nextRow, 5).Value = false;
                nextRow++;
            }

            ExcelWorkbookHelper.SaveAndAutoFit(workbook, GlobalConstants.UsersDataExcelPath, sheet);
        }

        /// <summary>
        /// Reads all persisted customer credentials from the <c>LoginInfo</c> sheet in <c>UsersData.xlsx</c>.
        /// </summary>
        public static List<LoginCredentialRecord> GetAllLoginCredentials()
        {
            return ExcelWorkbookHelper.ReadRowsFromSheet(
                GlobalConstants.UsersDataExcelPath,
                LoginInfoSheet,
                (sheet, row) =>
                {
                    string email = sheet.Cell(row, 3).GetString().Trim();
                    if (string.IsNullOrWhiteSpace(email))
                    {
                        return null;
                    }

                    IXLCell activeCell = sheet.Cell(row, 5);
                    bool isCurrentlyUsed = activeCell.DataType == XLDataType.Boolean
                        ? activeCell.GetBoolean()
                        : bool.TryParse(activeCell.GetString().Trim(), out bool parsed) && parsed;

                    return new LoginCredentialRecord
                    {
                        EntryId = sheet.Cell(row, 1).GetString().Trim(),
                        UserName = sheet.Cell(row, 2).GetString().Trim(),
                        Email = email,
                        Password = sheet.Cell(row, 4).GetString().Trim(),
                        IsCurrentlyUsed = isCurrentlyUsed
                    };
                });
        }

        /// <summary>
        /// Reads all synthetic registration records from the <c>RegisteredUsers</c> sheet in <c>UsersData.xlsx</c>.
        /// </summary>
        public static List<RegistrationUserRecord> GetRegisteredUsers()
        {
            return ExcelWorkbookHelper.ReadRowsFromSheet(
                GlobalConstants.UsersDataExcelPath,
                RegisteredUsersSheet,
                (sheet, row) =>
                {
                    string firstName = sheet.Cell(row, 2).GetString().Trim();
                    string lastName = sheet.Cell(row, 3).GetString().Trim();
                    string email = sheet.Cell(row, 4).GetString().Trim();

                    if (string.IsNullOrWhiteSpace(firstName) &&
                        string.IsNullOrWhiteSpace(lastName) &&
                        string.IsNullOrWhiteSpace(email))
                    {
                        return null;
                    }

                    return new RegistrationUserRecord
                    {
                        EntryId = sheet.Cell(row, 1).GetString().Trim(),
                        FirstName = firstName,
                        LastName = lastName,
                        Email = email,
                        Password = sheet.Cell(row, 5).GetString(),
                        ConfirmPassword = sheet.Cell(row, 6).GetString()
                    };
                });
        }

        internal static void EnsureLoginInfoHeaders(IXLWorksheet sheet) =>
            ExcelWorkbookHelper.ApplyHeaders(sheet, LoginInfoHeaders);

        private static int GetNextPrefixedSequence(IXLWorksheet sheet, int columnIndex, string prefix)
        {
            int maxNumber = 0;
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            for (int row = 2; row <= lastRow; row++)
            {
                string value = sheet.Cell(row, columnIndex).GetString().Trim();
                if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(value[prefix.Length..], out int parsedNumber) &&
                    parsedNumber > maxNumber)
                {
                    maxNumber = parsedNumber;
                }
            }

            return maxNumber + 1;
        }
    }
}