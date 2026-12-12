using System;
using Automation_Assignment.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Automation_Assignment.TestMethods
{
    /// <summary>
    /// Assembly-level test fixture managing one-time WebDriver startup before any test runs
    /// and guaranteed browser teardown after the entire suite completes.
    /// </summary>
    [TestClass]
    public class TestAssemblySetup
    {
        /// <summary>
        /// Initializes and maximizes the shared ChromeDriver instance once per test assembly run.
        /// </summary>
        [AssemblyInitialize]
        public static void AssemblyInit(TestContext context)
        {
            ManageDriver.InitializeDriver();
            ManageDriver.MaximizeWindow();
            // ReportManager.InitializeReport(); // Deferred until SEL-01..SEL-06 core flows are verified
            Console.WriteLine("Assembly initialization: Driver initialized and window maximized.");
        }

        /// <summary>
        /// Closes and disposes the shared ChromeDriver instance after all test methods complete.
        /// </summary>
        [AssemblyCleanup]
        public static void AssemblyCleanup()
        {
            // ReportManager.FlushReport(); // Deferred until SEL-01..SEL-06 core flows are verified
            ManageDriver.CloseDriver();
            Console.WriteLine("Assembly cleanup: Cleaning up global resources.");
        }
    }
}