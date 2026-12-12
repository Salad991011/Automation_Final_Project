using System;
using Automation_Assignment.Data;
using Automation_Assignment.POM;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenQA.Selenium;

namespace Automation_Assignment.Helpers
{
    /// <summary>
    /// Manages authenticated user session transitions across data-driven test iterations
    /// so tests reuse active logins when the actor hasn't changed and cleanly switch accounts when needed.
    /// </summary>
    public static class TestSessionHelper
    {
        /// <summary>
        /// Ensures the browser is authenticated as <paramref name="targetEmail"/>, logging out any
        /// previous session and performing a fresh login only when the active user changes.
        /// </summary>
        /// <returns>The verified active actor email.</returns>
        public static string EnsureAuthenticatedActor(
            IWebDriver driver,
            LoginPage loginPage,
            string currentEmail,
            string targetEmail,
            string targetPassword,
            string contextTag)
        {
            // Reuse existing session if the same actor is already logged in
            if (string.Equals(currentEmail, targetEmail, StringComparison.OrdinalIgnoreCase)
                && loginPage.IsUserLoggedIn())
            {
                return currentEmail;
            }

            loginPage.LogoutIfPresent();
            loginPage.NavigateToLogin(GlobalConstants.LoginUrl);
            loginPage.LoginAs(targetEmail, targetPassword);

            bool redirectedHome = false;
            try
            {
                redirectedHome = CommonMethods.CreateWait(driver, timeoutSeconds: 5).Until(drv =>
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
                $"{contextTag} failed to authenticate actor '{targetEmail}' before executing action.");

            return targetEmail;
        }
    }
}