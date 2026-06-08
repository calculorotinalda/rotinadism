using System;
using System.IO;
using Xunit;
using RotinaDISM.Core.Models;
using RotinaDISM.Infrastructure.Services;

namespace RotinaDISM.Tests
{
    public class ServiceTests
    {
        [Fact]
        public void TestDriverVersionComparison()
        {
            // Test version comparison logic which determines obsolete drivers
            var service = new DriverService();
            
            // Reflection call or verify via indirect comparison
            var obsoleteList = service.DetectObsoleteDriversAsync(new System.Collections.Generic.List<DriverInfo>
            {
                new DriverInfo { ProviderName = "Intel", ClassName = "Net", OriginalName = "netw.inf", DriverVersion = "12.2.0.1", DriverDate = "2020-01-01" },
                new DriverInfo { ProviderName = "Intel", ClassName = "Net", OriginalName = "netw.inf", DriverVersion = "12.3.0.2", DriverDate = "2021-01-01" }
            }).Result;

            Assert.Single(obsoleteList);
            Assert.True(obsoleteList[0].IsObsolete);
            Assert.Equal("12.2.0.1", obsoleteList[0].DriverVersion);
        }

        [Fact]
        public void TestSettingsServiceInitialization()
        {
            // SettingsService initializes SQLite database on constructor
            var settings = new SettingsService();
            
            var defaultLang = settings.GetLanguage();
            Assert.NotNull(defaultLang);
            Assert.Equal("pt", defaultLang);

            settings.SetLanguage("en");
            Assert.Equal("en", settings.GetLanguage());

            // Reset back
            settings.SetLanguage("pt");
        }

        [Fact]
        public void TestSystemInfoRamPercentage()
        {
            var sysInfo = new SystemInfo
            {
                RamTotalGb = 16.0,
                RamUsedGb = 4.0
            };

            Assert.Equal(25.0, sysInfo.RamUsagePercent);
        }
    }
}
