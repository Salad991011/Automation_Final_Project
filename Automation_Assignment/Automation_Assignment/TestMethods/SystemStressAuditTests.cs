using System;
using System.Collections.Generic;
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
    public class SystemStressAuditTests
    {
        private const string ProbeValidPassword = "EduShop@1234";

        [TestMethod]
        [TestCategory("SEL-01")]
        [TestCategory("SEL-02")]
        [TestCategory("SEL-03")]
        [TestCategory("AdversarialAudit")]
        public void Audit_SEL01_SEL02_SEL03_ForLoggableDefects()
        {
            var driver = ManageDriver.driver
                ?? throw new InvalidOperationException("WebDriver is not initialized.");

            var registerPage = new RegisterPage(driver);
            var loginPage = new LoginPage(driver);
            var homePage = new HomePage(driver);

            string registerUrl = $"{GlobalConstants.BaseUrl.TrimEnd('/')}/register";
            string loginUrl = $"{GlobalConstants.BaseUrl.TrimEnd('/')}/login";

            var allDefects = new List<DiscoveredDefectRecord>();

            // 1. SEL-01 Audit: Registration form boundary, XSS, SQLi & buffer-overflow stress
            loginPage.LogoutIfPresent();
            allDefects.AddRange(AdversarialAuditHelper.RunVectorAudit(
                driver,
                moduleTag: "SEL-01 (Registration)",
                vectors: GlobalConstants.SharedAdversarialVectors,
                executeAction: vector =>
                {
                    registerPage.NavigateToRegister(registerUrl);
                    string probeEmail = $"probe_{vector.VectorId.ToLowerInvariant()}_{Guid.NewGuid():N}@university.edu";
                    registerPage.AttemptRegistrationProbe(
                        firstName: vector.Payload,
                        lastName: "AuditProbe",
                        email: probeEmail,
                        password: ProbeValidPassword,
                        confirmPassword: ProbeValidPassword);
                },
                evaluateDomainDefect: vector =>
                {
                    if (!registerPage.IsFormResponsiveAndIntact() && registerPage.IsStillOnRegisterPage())
                    {
                        return "Registration form became unresponsive or froze after input.";
                    }

                    // Pure whitespace/control chars or 512/2048-char overflow in FirstName should not create a valid account
                    bool isInvalidOrOverflowName = string.IsNullOrWhiteSpace(vector.Payload)
                        || vector.Payload.Length > 100;

                    if (isInvalidOrOverflowName && !registerPage.IsStillOnRegisterPage())
                    {
                        long scrollWidth = Convert.ToInt64(((IJavaScriptExecutor)driver)
                            .ExecuteScript("return document.documentElement.scrollWidth;"));
                        long innerWidth = Convert.ToInt64(((IJavaScriptExecutor)driver)
                            .ExecuteScript("return window.innerWidth;"));

                        loginPage.LogoutIfPresent();

                        string layoutNote = scrollWidth > innerWidth
                            ? $" AND broke navbar layout (scrollWidth={scrollWidth}px vs viewport={innerWidth}px)."
                            : ".";

                        return $"Accepted invalid/overflow FirstName (len={vector.Payload.Length}) and created an account{layoutNote}";
                    }

                    return null;
                }));

            // 2. SEL-02 Audit: Login auth-bypass, XSS, Unicode & overflow stress
            loginPage.LogoutIfPresent();
            allDefects.AddRange(AdversarialAuditHelper.RunVectorAudit(
                driver,
                moduleTag: "SEL-02 (Login)",
                vectors: GlobalConstants.SharedAdversarialVectors,
                executeAction: vector =>
                {
                    loginPage.NavigateToLogin(loginUrl);
                    loginPage.AttemptLoginProbe(email: vector.Payload, password: vector.Payload);
                },
                evaluateDomainDefect: vector =>
                {
                    if (loginPage.IsUserLoggedIn())
                    {
                        loginPage.LogoutIfPresent();
                        return $"CRITICAL Auth Bypass: Logged in using adversarial payload '{vector.Category}'.";
                    }

                    if (!loginPage.IsFormResponsiveAndIntact())
                    {
                        return "Login form controls became unresponsive or disappeared after payload.";
                    }

                    return null;
                }));

            // 3. SEL-03 Audit: Live catalog image hygiene + adversarial search stress
            List<LoginCredentialRecord> actors = CatalogExcelHelper.EnsureAndGetActiveUsers();
            LoginCredentialRecord actor = actors.First();

            TestSessionHelper.EnsureAuthenticatedActor(
                driver,
                loginPage,
                string.Empty,
                actor.Email,
                actor.Password,
                "[AUDIT-SEL03]");

            homePage.NavigateToHome(GlobalConstants.HomePageUrl);
            List<string> brokenImages = homePage.GetBrokenProductImageSources();
            if (brokenImages.Count > 0)
            {
                allDefects.Add(new DiscoveredDefectRecord
                {
                    BugId = $"{GlobalConstants.BugIdPrefix}{allDefects.Count + 1:D2}",
                    Module = "SEL-03 (Catalog UI)",
                    VectorId = "IMG-01",
                    Category = "BrokenProductThumbnails",
                    PayloadPreview = "GET / (Home Catalog Grid)",
                    ExpectedBehavior = "All visible product cards must render valid loaded images (naturalWidth > 0)",
                    ActualSymptom = $"Found {brokenImages.Count} broken product image(s): {string.Join("; ", brokenImages.Take(5))}",
                    DetectedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
                });
            }

            allDefects.AddRange(AdversarialAuditHelper.RunVectorAudit(
                driver,
                moduleTag: "SEL-03 (ProductSearch)",
                vectors: GlobalConstants.SharedAdversarialVectors,
                executeAction: vector =>
                {
                    homePage.NavigateToHome(GlobalConstants.HomePageUrl);
                    string beforeCounter = homePage.GetCounterRawText();
                    homePage.SearchProduct(vector.Payload);
                    homePage.WaitForSearchSettled("Empty", beforeCounter);
                },
                evaluateDomainDefect: vector =>
                {
                    if (!homePage.IsSearchBarResponsiveAndIntact())
                    {
                        return "Hero search bar froze or disappeared after query.";
                    }

                    // Whitespace-only query (VEC-08) is allowed to keep all products; all other probes must return 0
                    if (string.IsNullOrWhiteSpace(vector.Payload))
                    {
                        return null;
                    }

                    int displayedCards = homePage.GetDisplayedProductCardCount();
                    int reportedCount = homePage.GetReportedProductsCount();

                    if (displayedCards > 0 || reportedCount > 0)
                    {
                        return $"Unescaped query bug: '{vector.Category}' returned {displayedCards} card(s) (counter reported: {reportedCount}) instead of 0.";
                    }

                    return null;
                }));

            // Re-number Bug IDs sequentially across all modules and export if any bugs were caught
            for (int i = 0; i < allDefects.Count; i++)
            {
                allDefects[i].BugId = $"{GlobalConstants.BugIdPrefix}{i + 1:D2}";
            }

            AdversarialAuditHelper.ExportAndAssertZeroDefects(allDefects, "SEL-01/02/03 Stress Audit");
        }
    }
}