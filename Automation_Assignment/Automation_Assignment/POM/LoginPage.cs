using System;
using System.Linq;
using Automation_Assignment.Helpers;
using OpenQA.Selenium;

namespace Automation_Assignment.POM
{
    public class LoginPage
    {
        private readonly IWebDriver _driver;

        private static readonly By EmailInput = By.XPath("//input[@placeholder='you@example.com']");
        private static readonly By PasswordInput = By.XPath("//input[@placeholder='••••••••']");
        private static readonly By SubmitLoginButton = By.XPath("//button[@type='submit']");
        private static readonly By ErrorMessageElement = By.XPath("//div[@class='alert alert-danger alert-dismissible']");
        private static readonly By LogoutButtonOrLink = By.XPath("//a[@class='dropdown-item text-danger']");
        private static readonly By UserDropdownToggle =
            By.XPath("//li[contains(@class,'dropdown')]//a[contains(@class,'dropdown-toggle')]");

        public LoginPage(IWebDriver? driver = null)
        {
            _driver = driver ?? ManageDriver.driver
                ?? throw new InvalidOperationException("WebDriver is not initialized.");
        }

        public void NavigateToLogin(string loginUrl)
        {
            _driver.Navigate().GoToUrl(loginUrl);
            CommonMethods.WaitForVisible(_driver, EmailInput);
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

        public void ClickLogin()
        {
            CommonMethods.WaitForClickable(_driver, SubmitLoginButton).Click();
        }

        public bool TryClickLogin()
        {
            try
            {
                IWebElement button = CommonMethods.WaitForVisible(_driver, SubmitLoginButton, timeoutSeconds: 3);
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

        public void LoginAs(string email, string password)
        {
            EnterEmail(email);
            EnterPassword(password);
            ClickLogin();
        }

        public void AttemptLoginProbe(string email, string password)
        {
            EnterEmail(email);
            EnterPassword(password);
            TryClickLogin();
        }

        public bool IsErrorMessageDisplayed()
        {
            try
            {
                return CommonMethods.WaitForVisible(_driver, ErrorMessageElement, timeoutSeconds: 5).Displayed;
            }
            catch (WebDriverTimeoutException)
            {
                return false;
            }
        }

        public string GetErrorMessage()
        {
            try
            {
                return CommonMethods.WaitForVisible(_driver, ErrorMessageElement, timeoutSeconds: 5).Text.Trim();
            }
            catch (WebDriverTimeoutException)
            {
                return string.Empty;
            }
        }

        public bool IsUserLoggedIn()
        {
            try
            {
                return _driver.FindElements(UserDropdownToggle).Any(el => el.Displayed);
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
                IWebElement email = _driver.FindElement(EmailInput);
                IWebElement password = _driver.FindElement(PasswordInput);
                IWebElement submit = _driver.FindElement(SubmitLoginButton);
                return email.Displayed && email.Enabled
                    && password.Displayed && password.Enabled
                    && submit.Displayed;
            }
            catch
            {
                return false;
            }
        }

        public void LogoutIfPresent()
        {
            try
            {
                IWebElement toggle = CommonMethods.WaitForClickable(_driver, UserDropdownToggle, timeoutSeconds: 3);
                try
                {
                    toggle.Click();
                }
                catch (Exception ex) when (ex is WebDriverException || ex is InvalidOperationException)
                {
                    ((IJavaScriptExecutor)_driver).ExecuteScript("arguments[0].click();", toggle);
                }

                IWebElement logout = CommonMethods.WaitForClickable(_driver, LogoutButtonOrLink, timeoutSeconds: 3);
                try
                {
                    logout.Click();
                }
                catch (Exception ex) when (ex is WebDriverException || ex is InvalidOperationException)
                {
                    ((IJavaScriptExecutor)_driver).ExecuteScript("arguments[0].click();", logout);
                }

                CommonMethods.WaitForVisible(_driver, EmailInput, timeoutSeconds: 5);
            }
            catch (Exception)
            {
                // Fallback: clear client-side auth tokens if navbar layout was broken by overflow payload
                try
                {
                    ((IJavaScriptExecutor)_driver).ExecuteScript(
                        "window.localStorage.clear(); window.sessionStorage.clear();");
                }
                catch
                {
                    // Ignore if driver is on an error page
                }
            }
        }
    }
}