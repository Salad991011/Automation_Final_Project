using System;
using System.Collections.Generic;
using System.Linq;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using OpenQA.Selenium;

namespace Automation_Assignment.POM
{
    public class RegisterPage
    {
        private readonly IWebDriver _driver;

        private static readonly By FirstNameInput = By.XPath("//input[@placeholder='John']");
        private static readonly By LastNameInput = By.XPath("//input[@placeholder='Doe']");
        private static readonly By EmailInput = By.XPath("//input[@placeholder='you@university.edu']");
        private static readonly By PasswordInput = By.XPath("//input[@formcontrolname='password']");
        private static readonly By ConfirmPasswordInput = By.XPath("//input[@formcontrolname='confirmPassword']");
        private static readonly By CreateAccountButton = By.XPath("//button[@type='submit']");
        private static readonly By SignInLink = By.XPath("//a[@class='text-primary fw-semibold']");

        private static readonly By FormFeedbackMessages =
            By.XPath("//div[contains(@class,'invalid-feedback') or contains(@class,'alert-danger') or contains(@class,'text-danger')]");

        public RegisterPage(IWebDriver? driver = null)
        {
            _driver = driver ?? ManageDriver.driver
                ?? throw new InvalidOperationException("WebDriver is not initialized.");
        }

        public void NavigateToRegister(string registerUrl)
        {
            _driver.Navigate().GoToUrl(registerUrl);
            CommonMethods.WaitForVisible(_driver, FirstNameInput);
        }

        public void EnterFirstName(string firstName)
        {
            IWebElement element = CommonMethods.WaitForVisible(_driver, FirstNameInput);
            element.Clear();
            if (!string.IsNullOrEmpty(firstName))
            {
                element.SendKeys(firstName);
            }
        }

        public void EnterLastName(string lastName)
        {
            IWebElement element = CommonMethods.WaitForVisible(_driver, LastNameInput);
            element.Clear();
            if (!string.IsNullOrEmpty(lastName))
            {
                element.SendKeys(lastName);
            }
        }

        public void EnterEmail(string email)
        {
            IWebElement element = CommonMethods.WaitForVisible(_driver, EmailInput);
            element.Clear();
            if (!string.IsNullOrEmpty(email))
            {
                element.SendKeys(email);
            }
        }

        public void EnterPassword(string password)
        {
            IWebElement element = CommonMethods.WaitForVisible(_driver, PasswordInput);
            element.Clear();
            if (!string.IsNullOrEmpty(password))
            {
                element.SendKeys(password);
            }
        }

        public void EnterConfirmPassword(string confirmPassword)
        {
            IWebElement element = CommonMethods.WaitForVisible(_driver, ConfirmPasswordInput);
            element.Clear();
            if (!string.IsNullOrEmpty(confirmPassword))
            {
                element.SendKeys(confirmPassword);
            }
        }

        public void ClickCreateAccount()
        {
            IWebElement button = CommonMethods.WaitForClickable(_driver, CreateAccountButton);
            button.Click();
        }

        public bool TryClickCreateAccount()
        {
            try
            {
                IWebElement button = CommonMethods.WaitForVisible(_driver, CreateAccountButton, timeoutSeconds: 3);
                if (!button.Enabled)
                {
                    return false;
                }

                button.Click();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void RegisterCustomer(
            string firstName,
            string lastName,
            string email,
            string password,
            string confirmPassword)
        {
            EnterFirstName(firstName);
            EnterLastName(lastName);
            EnterEmail(email);
            EnterPassword(password);
            EnterConfirmPassword(confirmPassword);
            ClickCreateAccount();
        }

        public void AttemptRegistrationProbe(
            string firstName,
            string lastName,
            string email,
            string password,
            string confirmPassword)
        {
            EnterFirstName(firstName);
            EnterLastName(lastName);
            EnterEmail(email);
            EnterPassword(password);
            EnterConfirmPassword(confirmPassword);
            TryClickCreateAccount();
        }

        public bool IsRedirectedToHome(string baseUrl = GlobalConstants.BaseUrl)
        {
            return CommonMethods.CreateWait(_driver).Until(drv =>
            {
                string currentUrl = drv.Url.TrimEnd('/');
                string expectedBase = baseUrl.TrimEnd('/');
                return currentUrl.Equals(expectedBase, StringComparison.OrdinalIgnoreCase)
                    || currentUrl.StartsWith(expectedBase + "/#", StringComparison.OrdinalIgnoreCase)
                    || currentUrl.StartsWith(expectedBase + "/home", StringComparison.OrdinalIgnoreCase);
            });
        }

        public bool IsStillOnRegisterPage()
        {
            try
            {
                return _driver.Url.Contains("/register", StringComparison.OrdinalIgnoreCase)
                    && _driver.FindElements(FirstNameInput).Any(e => e.Displayed);
            }
            catch
            {
                return false;
            }
        }

        public bool IsFormResponsiveAndIntact()
        {
            try
            {
                IWebElement firstName = _driver.FindElement(FirstNameInput);
                IWebElement email = _driver.FindElement(EmailInput);
                IWebElement submit = _driver.FindElement(CreateAccountButton);
                return firstName.Displayed && firstName.Enabled
                    && email.Displayed && email.Enabled
                    && submit.Displayed;
            }
            catch
            {
                return false;
            }
        }

        public List<string> GetDisplayedFeedbackMessages()
        {
            try
            {
                return _driver.FindElements(FormFeedbackMessages)
                    .Where(el => el.Displayed)
                    .Select(el => el.Text.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch
            {
                return new List<string>();
            }
        }

        public void ClickSignInLink()
        {
            CommonMethods.WaitForClickable(_driver, SignInLink).Click();
        }
    }
}