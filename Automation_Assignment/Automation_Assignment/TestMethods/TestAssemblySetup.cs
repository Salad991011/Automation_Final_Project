using System;
using Automation_Assignment.Data;
using Automation_Assignment.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Automation_Assignment.TestMethods
{
    /// <summary>
    /// Assembly-level test fixture managing one-time WebDriver startup, ExtentSparkReporter
    /// initialization/flushing, and guaranteed browser teardown after the suite completes.
    /// </summary>
    [TestClass]
    public class TestAssemblySetup
    {
        /// <summary>
        /// Initializes reporting folders/reporter and maximizes the shared ChromeDriver instance.
        /// </summary>
        [AssemblyInitialize]
        public static void AssemblyInit(TestContext context)
        {
            ExtentReportManager.InitializeReport();
            ManageDriver.InitializeDriver();
            ManageDriver.MaximizeWindow();
            Console.WriteLine("Assembly initialization: Driver initialized and window maximized.");
            Console.WriteLine($"ExtentReport path: {GlobalConstants.ReportFilePath}");
        }

        /// <summary>
        /// Flushes the ExtentSparkReporter HTML file and closes the shared ChromeDriver instance.
        /// </summary>
        [AssemblyCleanup]
        public static void AssemblyCleanup()
        {
            ExtentReportManager.FlushReport();
            ManageDriver.CloseDriver();
            Console.WriteLine($"Assembly cleanup: Report generated at {GlobalConstants.ReportFilePath}");
        }
    }
}