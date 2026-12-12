using System.Collections.Generic;
using System.Linq;
using Automation_Assignment.AssistantMethod;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using Automation_Assignment.POM;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Automation_Assignment.TestMethods
{
    [TestClass]
    public class RegistrationTests
    {
        [TestMethod]
        [TestCategory("SEL-02")]
        public void SEL02_RegisterCustomersFromRegisteredUsersSheet()
        {
            List<RegistrationUserRecord> generated = RegistrationExcelHelper.GenerateAndSaveUniqueUsers(count: 3);
            List<RegistrationUserRecord> registeredUsersFromSheet = RegistrationExcelHelper.GetRegisteredUsers();

            Assert.IsTrue(registeredUsersFromSheet.Count >= generated.Count, "Expected generated rows in RegisteredUsers sheet.");

            var generatedEmails = new HashSet<string>(generated.Select(u => u.Email));
            List<RegistrationUserRecord> usersToRegister = registeredUsersFromSheet
                .Where(u => generatedEmails.Contains(u.Email))
                .ToList();

            Assert.AreEqual(generated.Count, usersToRegister.Count, "Mismatch between generated users and RegisteredUsers sheet.");

            var loginPage = new LoginPage(ManageDriver.driver);
            var registerPage = new RegisterPage(ManageDriver.driver);
            var verifiedUsers = new List<RegistrationUserRecord>();

            foreach (RegistrationUserRecord user in usersToRegister)
            {
                loginPage.LogoutIfPresent();
                registerPage.NavigateToRegister(GlobalConstants.RegisterUrl);
                registerPage.RegisterCustomer(
                    user.FirstName,
                    user.LastName,
                    user.Email,
                    user.Password,
                    user.ConfirmPassword);

                bool redirectedToHome = registerPage.IsRedirectedToHome(GlobalConstants.HomePageUrl);
                Assert.IsTrue(
                    redirectedToHome,
                    $"Expected redirect to home '{GlobalConstants.HomePageUrl}' after registration for '{user.Email}', current URL: '{ManageDriver.driver?.Url}'.");

                verifiedUsers.Add(user);
            }

            RegistrationExcelHelper.SaveVerifiedLoginInfos(verifiedUsers);
        }
    }
}