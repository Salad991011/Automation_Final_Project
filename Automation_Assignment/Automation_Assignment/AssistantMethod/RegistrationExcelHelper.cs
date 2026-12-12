using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Automation_Assignment.Data;
using ClosedXML.Excel;

/*help create an excel file and pupulate it with uniquly generated users
to use for login
at LoginExcelHelper.cs 
then use these generated users to perform login testing and subsequent requirments*/

/*
 TestData can be empty without any excel files and it will automatically generate a file on test run with data 
-the excel file can either iteriate on existing data after rerunning login tests or registration, or start clean after deleting it each time
-valid login credentials are always randomly picked from generated registered users to perform valid login testing, 
-negative test cases are execluded from that.
*/

namespace Automation_Assignment.AssistantMethod
{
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

    public class LoginCredentialRecord
    {
        public string EntryId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public bool IsCurrentlyUsed { get; set; }
    }

    public static class RegistrationExcelHelper
    {
        public const int MaxUsersPerRun = 3;
        internal const string RegisteredUsersSheet = "RegisteredUsers";
        internal const string LoginInfoSheet = "LoginInfo";
        private const string EntryIdPrefix = "REG-";

        public static List<RegistrationUserRecord> GenerateAndSaveUniqueUsers(
            int count = MaxUsersPerRun,
            string firstNamePrefix = "Student",
            string lastName = "Tester")
        {
            if (count < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "User count must be at least 1.");
            }

            if (count > MaxUsersPerRun)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(count),
                    $"Cannot generate more than {MaxUsersPerRun} users per run.");
            }

            Directory.CreateDirectory(GlobalConstants.TestDataFolderPath);

            using XLWorkbook workbook = File.Exists(GlobalConstants.UsersDataExcelPath)
                ? new XLWorkbook(GlobalConstants.UsersDataExcelPath)
                : new XLWorkbook();

            IXLWorksheet sheet = GetOrCreateRegisteredUsersSheet(workbook);
            int nextSequence = GetNextEntrySequenceNumber(sheet, EntryIdPrefix);
            int nextIndex = GetNextStudentSequenceNumber(sheet, firstNamePrefix);
            int nextRow = (sheet.LastRowUsed()?.RowNumber() ?? 1) + 1;

            var generatedUsers = new List<RegistrationUserRecord>();

            for (int i = 0; i < count; i++)
            {
                string entryId = $"{EntryIdPrefix}{nextSequence + i:D2}";
                int currentNumber = nextIndex + i;
                string uniqueSuffix = $"{DateTime.UtcNow:yyyyMMddHHmmss}_{currentNumber}_{Guid.NewGuid().ToString("N")[..4]}";
                string password = $"EduShop@{DateTime.UtcNow:HHmmss}{currentNumber}";

                var user = new RegistrationUserRecord
                {
                    EntryId = entryId,
                    FirstName = $"{firstNamePrefix}{currentNumber}",
                    LastName = lastName,
                    Email = $"student_{uniqueSuffix}@university.edu",
                    Password = password,
                    ConfirmPassword = password
                };

                WriteRegisteredUserRow(sheet, nextRow, user);
                generatedUsers.Add(user);
                nextRow++;
            }

            sheet.Columns().AdjustToContents();
            workbook.SaveAs(GlobalConstants.UsersDataExcelPath);

            return generatedUsers;
        }

        public static void SaveVerifiedLoginInfo(RegistrationUserRecord user)
        {
            if (user == null)
            {
                throw new ArgumentNullException(nameof(user));
            }

            SaveVerifiedLoginInfos(new[] { user });
        }

        public static void SaveVerifiedLoginInfos(IEnumerable<RegistrationUserRecord> users)
        {
            if (users == null)
            {
                throw new ArgumentNullException(nameof(users));
            }

            List<RegistrationUserRecord> userList = users.ToList();
            if (userList.Count == 0)
            {
                return;
            }

            Directory.CreateDirectory(GlobalConstants.TestDataFolderPath);

            using XLWorkbook workbook = File.Exists(GlobalConstants.UsersDataExcelPath)
                ? new XLWorkbook(GlobalConstants.UsersDataExcelPath)
                : new XLWorkbook();

            IXLWorksheet sheet = GetOrCreateLoginInfoSheet(workbook);
            int nextRow = (sheet.LastRowUsed()?.RowNumber() ?? 1) + 1;
            int fallbackSequence = GetNextEntrySequenceNumber(sheet, EntryIdPrefix);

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

            sheet.Columns().AdjustToContents();
            workbook.SaveAs(GlobalConstants.UsersDataExcelPath);
        }

        public static List<LoginCredentialRecord> GetAllLoginCredentials()
        {
            if (!File.Exists(GlobalConstants.UsersDataExcelPath))
            {
                throw new FileNotFoundException("UsersData.xlsx was not found.", GlobalConstants.UsersDataExcelPath);
            }

            using var workbook = new XLWorkbook(GlobalConstants.UsersDataExcelPath);
            if (!workbook.Worksheets.TryGetWorksheet(LoginInfoSheet, out IXLWorksheet? sheet))
            {
                throw new InvalidOperationException($"Worksheet '{LoginInfoSheet}' does not exist in UsersData.xlsx.");
            }

            EnsureLoginInfoHeaders(sheet);

            var credentials = new List<LoginCredentialRecord>();
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            for (int row = 2; row <= lastRow; row++)
            {
                string email = sheet.Cell(row, 3).GetString().Trim();
                if (string.IsNullOrWhiteSpace(email))
                {
                    continue;
                }

                credentials.Add(new LoginCredentialRecord
                {
                    EntryId = sheet.Cell(row, 1).GetString().Trim(),
                    UserName = sheet.Cell(row, 2).GetString().Trim(),
                    Email = email,
                    Password = sheet.Cell(row, 4).GetString().Trim(),
                    IsCurrentlyUsed = ParseBoolCell(sheet.Cell(row, 5))
                });
            }

            return credentials;
        }

        public static LoginCredentialRecord GetLatestLoginCredential()
        {
            List<LoginCredentialRecord> all = GetAllLoginCredentials();
            if (all.Count == 0)
            {
                throw new InvalidOperationException($"Worksheet '{LoginInfoSheet}' contains no saved credentials.");
            }

            return all[^1];
        }

        public static List<RegistrationUserRecord> GetRegisteredUsers()
        {
            if (!File.Exists(GlobalConstants.UsersDataExcelPath))
            {
                throw new FileNotFoundException("UsersData.xlsx was not found.", GlobalConstants.UsersDataExcelPath);
            }

            using var workbook = new XLWorkbook(GlobalConstants.UsersDataExcelPath);
            if (!workbook.Worksheets.TryGetWorksheet(RegisteredUsersSheet, out IXLWorksheet? sheet))
            {
                throw new InvalidOperationException($"Worksheet '{RegisteredUsersSheet}' does not exist in UsersData.xlsx.");
            }

            EnsureRegisteredUsersHeaders(sheet);

            var users = new List<RegistrationUserRecord>();
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            for (int row = 2; row <= lastRow; row++)
            {
                string entryId = sheet.Cell(row, 1).GetString().Trim();
                string firstName = sheet.Cell(row, 2).GetString().Trim();
                string lastName = sheet.Cell(row, 3).GetString().Trim();
                string email = sheet.Cell(row, 4).GetString().Trim();
                string password = sheet.Cell(row, 5).GetString();
                string confirmPassword = sheet.Cell(row, 6).GetString();

                if (string.IsNullOrWhiteSpace(firstName) &&
                    string.IsNullOrWhiteSpace(lastName) &&
                    string.IsNullOrWhiteSpace(email))
                {
                    continue;
                }

                users.Add(new RegistrationUserRecord
                {
                    EntryId = entryId,
                    FirstName = firstName,
                    LastName = lastName,
                    Email = email,
                    Password = password,
                    ConfirmPassword = confirmPassword
                });
            }

            return users;
        }

        private static void WriteRegisteredUserRow(IXLWorksheet sheet, int row, RegistrationUserRecord user)
        {
            sheet.Cell(row, 1).Value = user.EntryId;
            sheet.Cell(row, 2).Value = user.FirstName;
            sheet.Cell(row, 3).Value = user.LastName;
            sheet.Cell(row, 4).Value = user.Email;
            sheet.Cell(row, 5).Value = user.Password;
            sheet.Cell(row, 6).Value = user.ConfirmPassword;
        }

        private static int GetNextEntrySequenceNumber(IXLWorksheet sheet, string prefix)
        {
            int maxNumber = 0;
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            for (int row = 2; row <= lastRow; row++)
            {
                string entryId = sheet.Cell(row, 1).GetString().Trim();
                if (entryId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(entryId[prefix.Length..], out int parsedNumber) &&
                    parsedNumber > maxNumber)
                {
                    maxNumber = parsedNumber;
                }
            }

            return maxNumber + 1;
        }

        private static int GetNextStudentSequenceNumber(IXLWorksheet sheet, string prefix)
        {
            int maxNumber = 0;
            int lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;

            for (int row = 2; row <= lastRow; row++)
            {
                string firstName = sheet.Cell(row, 2).GetString().Trim();
                if (firstName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    string suffix = firstName[prefix.Length..];
                    if (int.TryParse(suffix, out int parsedNumber) && parsedNumber > maxNumber)
                    {
                        maxNumber = parsedNumber;
                    }
                }
            }

            return maxNumber + 1;
        }

        private static IXLWorksheet GetOrCreateRegisteredUsersSheet(XLWorkbook workbook)
        {
            if (workbook.Worksheets.TryGetWorksheet(RegisteredUsersSheet, out IXLWorksheet? existing))
            {
                EnsureRegisteredUsersHeaders(existing);
                return existing;
            }

            IXLWorksheet sheet = workbook.Worksheets.Add(RegisteredUsersSheet);
            EnsureRegisteredUsersHeaders(sheet);
            return sheet;
        }

        private static void EnsureRegisteredUsersHeaders(IXLWorksheet sheet)
        {
            sheet.Cell(1, 1).Value = "Entry_ID";
            sheet.Cell(1, 2).Value = "First Name";
            sheet.Cell(1, 3).Value = "Last Name";
            sheet.Cell(1, 4).Value = "Email address";
            sheet.Cell(1, 5).Value = "Password";
            sheet.Cell(1, 6).Value = "Confirm Password";
        }

        internal static IXLWorksheet GetOrCreateLoginInfoSheet(XLWorkbook workbook)
        {
            if (workbook.Worksheets.TryGetWorksheet(LoginInfoSheet, out IXLWorksheet? existing))
            {
                EnsureLoginInfoHeaders(existing);
                return existing;
            }

            IXLWorksheet sheet = workbook.Worksheets.Add(LoginInfoSheet);
            EnsureLoginInfoHeaders(sheet);
            return sheet;
        }

        internal static void EnsureLoginInfoHeaders(IXLWorksheet sheet)
        {
            sheet.Cell(1, 1).Value = "Entry_ID";
            sheet.Cell(1, 2).Value = "User_Name";
            sheet.Cell(1, 3).Value = "Email";
            sheet.Cell(1, 4).Value = "Password";
            sheet.Cell(1, 5).Value = "IsCurrentlyUsed";
        }

        private static bool ParseBoolCell(IXLCell cell)
        {
            if (cell.DataType == XLDataType.Boolean)
            {
                return cell.GetBoolean();
            }

            return bool.TryParse(cell.GetString().Trim(), out bool result) && result;
        }
    }
}