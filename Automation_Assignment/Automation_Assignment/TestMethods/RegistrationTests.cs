using System;
using System.Collections.Generic;
using System.Linq;
using Automation_Assignment.AssistantMethod;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using Automation_Assignment.POM;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Automation_Assignment.TestMethods
{
    /// <summary>
    /// SEL-02: Data-driven customer registration test suite that generates unique user records
    /// into <c>UsersData.xlsx</c>, registers each customer via the UI, verifies home redirection,
    /// and persists verified accounts to <c>LoginInfo</c>.
    /// </summary>
    [TestClass]
    public class RegistrationTests
    {
        [TestMethod]
        [TestCategory("SEL-02")]
        public void SEL02_RegisterCustomersFromRegisteredUsersSheet()
        {
            // Arrange: Generate unique candidate users and reload them from UsersData.xlsx
            List<RegistrationUserRecord> generated = RegistrationAssistant.GenerateAndSaveUniqueUsers(count: 3);
            List<RegistrationUserRecord> registeredUsersFromSheet = RegistrationAssistant.GetRegisteredUsers();

            Assert.IsTrue(
                registeredUsersFromSheet.Count >= generated.Count,
                "Expected generated rows in RegisteredUsers sheet.");

            var generatedEmails = new HashSet<string>(
                generated.Select(u => u.Email),
                StringComparer.OrdinalIgnoreCase);

            List<RegistrationUserRecord> usersToRegister = registeredUsersFromSheet
                .Where(u => generatedEmails.Contains(u.Email))
                .ToList();

            Assert.AreEqual(
                generated.Count,
                usersToRegister.Count,
                "Mismatch between generated users and RegisteredUsers sheet.");

            var loginPage = new LoginPage(ManageDriver.driver);
            var registerPage = new RegisterPage(ManageDriver.driver);
            var verifiedUsers = new List<RegistrationUserRecord>();

            // Act & Assert: Register each candidate user and verify redirect to Home
            foreach (RegistrationUserRecord user in usersToRegister)
            {
                loginPage.LogoutIfPresent();
                registerPage.NavigateToRegister();
                registerPage.RegisterCustomer(
                    user.FirstName,
                    user.LastName,
                    user.Email,
                    user.Password,
                    user.ConfirmPassword);

                Assert.IsTrue(
                    registerPage.IsRedirectedToHome(),
                    $"Expected redirect to home '{GlobalConstants.HomePageUrl}' after registration for '{user.Email}', current URL: '{ManageDriver.driver?.Url}'.");

                verifiedUsers.Add(user);
            }

            // Clean up session state and persist verified credentials for downstream suites
            loginPage.LogoutIfPresent();
            RegistrationAssistant.SaveVerifiedLoginInfos(verifiedUsers);
        }
    }
}