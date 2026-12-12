using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Automation_Assignment.AssistantMethod;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using Automation_Assignment.POM;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Automation_Assignment.TestMethods
{
    /// <summary>
    /// SEL-01: Data-driven login verification suite that refreshes active and negative test cases
    /// from <c>UsersData.xlsx -> LoginTestCases</c>, executes each login scenario, and asserts
    /// either home redirection (valid credentials) or inline/alert validation feedback (negative cases).
    /// </summary>
    [TestClass]
    public class LoginTests
    {
        [TestMethod]
        [TestCategory("SEL-01")]
        [TestCategory("SEL-02")]
        public void SEL01_DataDrivenLoginFromLoginTestCasesSheet()
        {
            // Arrange: Auto-seed registered users if UsersData.xlsx is missing or empty
            EnsureLoginCredentialsAvailable();

            List<LoginTestCaseRecord> testCases = LoginAssistant.RefreshAndGetLoginTestCases(validSelectionCount: 3);
            Assert.IsTrue(testCases.Count > 0, "Expected login test cases in LoginTestCases sheet.");

            var loginPage = new LoginPage(ManageDriver.driver);

            // Act & Assert: Execute every positive and negative test row from LoginTestCases
            foreach (LoginTestCaseRecord testCase in testCases)
            {
                if (string.IsNullOrWhiteSpace(testCase.CaseName) &&
                    string.IsNullOrWhiteSpace(testCase.Email) &&
                    string.IsNullOrWhiteSpace(testCase.Password))
                {
                    continue;
                }

                string caseTag = string.IsNullOrWhiteSpace(testCase.SourceUserEntryId)
                    ? $"[{testCase.EntryId}] {testCase.CaseName}"
                    : $"[{testCase.EntryId} | {testCase.SourceUserEntryId}] {testCase.CaseName}";

                bool isSuccessCase = testCase.ExpectedResultType.Equals("Success", StringComparison.OrdinalIgnoreCase);

                if (isSuccessCase)
                {
                    Assert.IsFalse(
                        string.IsNullOrWhiteSpace(testCase.Email) || string.IsNullOrWhiteSpace(testCase.Password),
                        $"{caseTag} failed: 'Success' test case is missing Email or Password in LoginTestCases.");
                }

                loginPage.LogoutIfPresent();
                loginPage.NavigateToLogin();
                loginPage.LoginAs(testCase.Email, testCase.Password);

                if (isSuccessCase)
                {
                    Assert.IsTrue(
                        loginPage.IsRedirectedToHome(),
                        $"{caseTag} failed: expected redirect to '{GlobalConstants.HomePageUrl}' for '{testCase.Email}', actual URL: '{ManageDriver.driver?.Url}'.");
                }
                else
                {
                    AssertNegativeLoginCase(loginPage, testCase, caseTag);
                }
            }

            // Ensure clean logout so no active session leaks into subsequent test suites
            loginPage.LogoutIfPresent();
        }

        private static void EnsureLoginCredentialsAvailable()
        {
            if (File.Exists(GlobalConstants.UsersDataExcelPath) && HasUsableLoginInfoRows())
            {
                return;
            }

            new RegistrationTests().SEL02_RegisterCustomersFromRegisteredUsersSheet();
        }

        private static bool HasUsableLoginInfoRows()
        {
            try
            {
                return RegistrationAssistant.GetAllLoginCredentials()
                    .Any(c => !string.IsNullOrWhiteSpace(c.Email) && !string.IsNullOrWhiteSpace(c.Password));
            }
            catch
            {
                return false;
            }
        }

        private static void AssertNegativeLoginCase(LoginPage loginPage, LoginTestCaseRecord testCase, string caseTag)
        {
            string alertError = loginPage.GetErrorMessage();
            string inlineFeedback = loginPage.GetInlineValidationMessages();

            bool stayedOnLogin = ManageDriver.driver?.Url
                .TrimEnd('/')
                .Equals(GlobalConstants.LoginUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) ?? false;

            Assert.IsTrue(
                stayedOnLogin,
                $"{caseTag} failed: expected to remain on '{GlobalConstants.LoginUrl}', actual URL: '{ManageDriver.driver?.Url}'.");

            Assert.IsTrue(
                !string.IsNullOrWhiteSpace(alertError) || !string.IsNullOrWhiteSpace(inlineFeedback),
                $"{caseTag} failed: expected alert banner or '.invalid-feedback' message for '{testCase.Email}'.");

            if (!string.IsNullOrWhiteSpace(testCase.ExpectedMessage) &&
                !testCase.ExpectedMessage.StartsWith("PLACEHOLDER_", StringComparison.OrdinalIgnoreCase))
            {
                bool matchesAlert = alertError.Contains(testCase.ExpectedMessage, StringComparison.OrdinalIgnoreCase);
                bool matchesInline = inlineFeedback.Contains(testCase.ExpectedMessage, StringComparison.OrdinalIgnoreCase);

                Assert.IsTrue(
                    matchesAlert || matchesInline,
                    $"{caseTag} message mismatch. Expected containing '{testCase.ExpectedMessage}'. Alert: '{alertError}' | Inline: '{inlineFeedback}'.");
            }
        }
    }
}