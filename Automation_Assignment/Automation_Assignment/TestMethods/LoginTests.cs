using System;
using System.Collections.Generic;
using System.IO;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Automation_Assignment.AssistantMethod;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using Automation_Assignment.POM;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenQA.Selenium;

namespace Automation_Assignment.TestMethods
{
    [TestClass]
    public class LoginTests
    {
        private static readonly By InlineFeedbackLocator = By.XPath("//div[@class='invalid-feedback']");

        [TestMethod]
        [TestCategory("SEL-01")]
        [TestCategory("SEL-02")]
        public void SEL01_DataDrivenLoginFromLoginTestCasesSheet()
        {
            EnsureLoginCredentialsAvailable();

            List<LoginTestCaseRecord> testCases = LoginExcelHelper.RefreshAndGetLoginTestCases(validSelectionCount: 3);
            Assert.IsTrue(testCases.Count > 0, "Expected login test cases in LoginTestCases sheet.");

            var loginPage = new LoginPage(ManageDriver.driver);

            foreach (LoginTestCaseRecord testCase in testCases)
            {
                // Safely skip completely blank/null-like rows if any slip through
                if (string.IsNullOrWhiteSpace(testCase.CaseName) &&
                    string.IsNullOrWhiteSpace(testCase.Email) &&
                    string.IsNullOrWhiteSpace(testCase.Password))
                {
                    continue;
                }

                string caseTag = string.IsNullOrWhiteSpace(testCase.SourceUserEntryId)
                    ? $"[{testCase.EntryId}] {testCase.CaseName}"
                    : $"[{testCase.EntryId} | {testCase.SourceUserEntryId}] {testCase.CaseName}";

                if (testCase.ExpectedResultType.Equals("Success", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.IsFalse(
                        string.IsNullOrWhiteSpace(testCase.Email) || string.IsNullOrWhiteSpace(testCase.Password),
                        $"{caseTag} failed: 'Success' test case is missing Email or Password in LoginTestCases.");
                }

                loginPage.LogoutIfPresent();
                loginPage.NavigateToLogin(GlobalConstants.LoginUrl);
                loginPage.LoginAs(testCase.Email, testCase.Password);

                if (testCase.ExpectedResultType.Equals("Success", StringComparison.OrdinalIgnoreCase))
                {
                    bool redirectedHome = false;
                    try
                    {
                        redirectedHome = CommonMethods.CreateWait(ManageDriver.driver!, timeoutSeconds: 5).Until(drv =>
                            string.Equals(
                                drv.Url.TrimEnd('/'),
                                GlobalConstants.HomePageUrl.TrimEnd('/'),
                                StringComparison.OrdinalIgnoreCase));
                    }
                    catch (WebDriverTimeoutException)
                    {
                        redirectedHome = false;
                    }

                    Assert.IsTrue(
                        redirectedHome,
                        $"{caseTag} failed: expected redirect to '{GlobalConstants.HomePageUrl}' for '{testCase.Email}', actual URL: '{ManageDriver.driver?.Url}'.");
                }
                else
                {
                    // Covers negative/empty login scenarios (e.g., ValidEmailIncorrectPassword -> "Invalid email or password.",
                    // ValidEmailEmptyPassword -> "Password is required.", empty/invalid email & password cases).
                    // TODO: Expand registration negative/mismatch validation cases (missing/mismatched fields) when time permits,
                    // while keeping post-registration login verification active.
                    AssertNegativeLoginCase(loginPage, testCase, caseTag);
                }
            }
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
                return RegistrationExcelHelper.GetAllLoginCredentials()
                    .Any(c => !string.IsNullOrWhiteSpace(c.Email) && !string.IsNullOrWhiteSpace(c.Password));
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static void AssertNegativeLoginCase(LoginPage loginPage, LoginTestCaseRecord testCase, string caseTag)
        {
            string alertError = loginPage.GetErrorMessage().Trim();
            string inlineFeedback = GetInlineValidationMessages(ManageDriver.driver);
            bool stayedOnLogin = ManageDriver.driver?.Url
                .TrimEnd('/')
                .Equals(GlobalConstants.LoginUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) ?? false;

            bool hasAnyErrorMessage = !string.IsNullOrWhiteSpace(alertError) || !string.IsNullOrWhiteSpace(inlineFeedback);

            Assert.IsTrue(
                stayedOnLogin,
                $"{caseTag} failed: expected to remain on '{GlobalConstants.LoginUrl}', actual URL: '{ManageDriver.driver?.Url}'.");

            Assert.IsTrue(
                hasAnyErrorMessage,
                $"{caseTag} failed: expected alert banner or '.invalid-feedback' message for '{testCase.Email}'.");

            if (!string.IsNullOrWhiteSpace(testCase.ExpectedMessage) &&
                !testCase.ExpectedMessage.StartsWith("PLACEHOLDER_", StringComparison.OrdinalIgnoreCase))
            {
                bool matchesAlert = !string.IsNullOrWhiteSpace(alertError) &&
                    alertError.Contains(testCase.ExpectedMessage, StringComparison.OrdinalIgnoreCase);

                bool matchesInline = !string.IsNullOrWhiteSpace(inlineFeedback) &&
                    inlineFeedback.Contains(testCase.ExpectedMessage, StringComparison.OrdinalIgnoreCase);

                Assert.IsTrue(
                    matchesAlert || matchesInline,
                    $"{caseTag} message mismatch. Expected containing '{testCase.ExpectedMessage}'. Alert: '{alertError}' | Inline: '{inlineFeedback}'.");
            }
        }

        private static string GetInlineValidationMessages(IWebDriver? driver)
        {
            if (driver == null)
            {
                return string.Empty;
            }

            try
            {
                var messages = driver.FindElements(InlineFeedbackLocator)
                    .Where(el => el.Displayed)
                    .Select(el => el.Text.Trim())
                    .Where(text => !string.IsNullOrWhiteSpace(text))
                    .Distinct();

                return string.Join(" | ", messages);
            }
            catch (NoSuchElementException)
            {
                return string.Empty;
            }
            catch (StaleElementReferenceException)
            {
                return string.Empty;
            }
        }
    }
}
/* I added extra assertions here for when 
  * ValidEmailIncorrectPassword/Invalid email or password/ValidEmailEmptyPassword/Password 
  * is required and other missing and/or missmatching fields in registration test methods
  * I haven't done that due to time limiations 
  * but still assert for logging in after registration and other stuff*/