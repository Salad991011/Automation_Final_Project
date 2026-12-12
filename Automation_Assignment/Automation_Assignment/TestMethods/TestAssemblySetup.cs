using System;
using Automation_Assignment.Helpers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Automation_Assignment.TestMethods
{
    [TestClass]
    public class TestAssemblySetup
    {
        [AssemblyInitialize]
        public static void AssemblyInit(TestContext context)
        {
            ManageDriver.InitializeDriver();
            ManageDriver.MaximizeWindow();
            //ReportManager.InitializeReport();
            Console.WriteLine("Assembly initialization: Driver initialized and window maximized.");
        }

        [AssemblyCleanup]
        public static void AssemblyCleanup()
        {
            //ReportManager.FlushReport();
            ManageDriver.CloseDriver();
            Console.WriteLine("Assembly cleanup: Cleaning up global resources.");
        }
    }
}