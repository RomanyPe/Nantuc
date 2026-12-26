using Nantuc.VmApplication.Default;
using Nantuc.VmApplication.Project;

namespace Nantuc.Tests.Utils;

public class RamFileServiceTests
{
    private sealed class TestConfig : IProjectFilesConfig
    {
        public string BaseDirectory { get; init; } = "/base";
        public string ProjectPath { get; init; } = "/base/project";
        public string IncludePath { get; init; } = "/base/include";
        public IReadOnlyList<string> ExtensionsNanasm { get; init; } = [".asm", ".nanasm"];
        public IReadOnlyList<string> ExtensionsNantucC { get; init; } = [".c", ".nc"];
    }

    // ================================================================
    // CRUD
    // ================================================================

    [Fact]
    public void SaveFile_ThenExist_ReturnsTrue()
    {
        var fs = new RamFileService();
        fs.SaveFile("a.nc", "x");
        Assert.True(fs.Exist("a.nc"));
    }

    [Fact]
    public void SaveFile_ThenRead_ReturnsSameContent()
    {
        var fs = new RamFileService();
        fs.SaveFile("a.nc", "content");
        Assert.Equal("content", fs.ReadFile("a.nc"));
    }

    [Fact]
    public void Exist_ForUnknownFile_ReturnsFalse()
    {
        var fs = new RamFileService();
        Assert.False(fs.Exist("nope.nc"));
    }

    [Fact]
    public void ReadFile_ForUnknownFile_ThrowsKeyNotFound()
    {
        var fs = new RamFileService();
        Assert.Throws<KeyNotFoundException>(() => fs.ReadFile("nope.nc"));
    }

    [Fact]
    public void SaveFile_OverwritesContent()
    {
        var fs = new RamFileService();
        fs.SaveFile("a.nc", "first");
        fs.SaveFile("a.nc", "second");
        Assert.Equal("second", fs.ReadFile("a.nc"));
    }

    // ================================================================
    // Нормализация путей
    // ================================================================

    [Theory]
    [InlineData("src/main.nc")]
    [InlineData(@"src\main.nc")]
    [InlineData("./src/main.nc")]
    [InlineData("src//main.nc")]
    [InlineData("src/./main.nc")]
    [InlineData("src/sub/../main.nc")]
    public void Exist_ResolvesEquivalentPathForms(string lookupPath)
    {
        var fs = new RamFileService();
        fs.SaveFile("src/main.nc", "x");
        Assert.True(fs.Exist(lookupPath));
    }

    [Fact]
    public void Save_WithBackslashes_ReadWithSlashes()
    {
        var fs = new RamFileService();
        fs.SaveFile(@"src\main.nc", "content");
        Assert.Equal("content", fs.ReadFile("src/main.nc"));
    }

    [Fact]
    public void AbsoluteAndRelativePaths_AreDistinctFiles()
    {
        var fs = new RamFileService();
        fs.SaveFile("/file.nc", "x");
        Assert.True(fs.Exist("/file.nc"));
        Assert.False(fs.Exist("file.nc"));
    }

    [Fact]
    public void ParentRef_DoesNotEscapeAbsoluteRoot()
    {
        var fs = new RamFileService();
        fs.SaveFile("/file.nc", "x");
        Assert.True(fs.Exist("/../file.nc"));
    }

    // ================================================================
    // Регистрозависимость
    // ================================================================

    [Fact]
    public void Exist_IsCaseInsensitiveByDefault()
    {
        var fs = new RamFileService();
        fs.SaveFile("src/Main.nc", "x");
        Assert.True(fs.Exist("src/main.NC"));
    }

    [Fact]
    public void Exist_IsCaseSensitive_WhenConfigured()
    {
        var fs = new RamFileService(caseSensitive: true);
        fs.SaveFile("src/Main.nc", "x");
        Assert.False(fs.Exist("src/main.nc"));
        Assert.True(fs.Exist("src/Main.nc"));
    }

    // ================================================================
    // Combine
    // ================================================================

    [Theory]
    [InlineData("src", "main.nc", "src/main.nc")]
    [InlineData("src/", "main.nc", "src/main.nc")]
    [InlineData("src", "./main.nc", "src/main.nc")]
    [InlineData("src", "sub/main.nc", "src/sub/main.nc")]
    [InlineData("src/sub", "../main.nc", "src/main.nc")]
    [InlineData(@"src\sub", "main.nc", "src/sub/main.nc")]
    public void Combine_ProducesNormalizedPath(string p1, string p2, string expected)
    {
        var fs = new RamFileService();
        Assert.Equal(expected, fs.Combine(p1, p2));
    }

    [Fact]
    public void Combine_ThenSave_ThenRead_RoundTrips()
    {
        var fs = new RamFileService();
        var path = fs.Combine("src", "main.nc");
        fs.SaveFile(path, "hello");
        Assert.Equal("hello", fs.ReadFile("src/main.nc"));
    }

    // ================================================================
    // GetNameFiles - реальные расширения (.asm/.nanasm/.c/.nc)
    // ================================================================

    [Theory]
    [InlineData("a.c", true)]
    [InlineData("a.nc", true)]
    [InlineData("a.asm", true)]
    [InlineData("a.nanasm", true)]
    [InlineData("a.cpp", false)]
    [InlineData("a.txt", false)]
    [InlineData("a", false)]
    public void GetNameFiles_FiltersByRealExtensions(string fileName, bool expected)
    {
        var fs = new RamFileService();
        fs.SaveFile(fileName, "x");

        var result = fs.GetNameFiles(new TestConfig()).ToList();

        Assert.Equal(expected, result.Contains(fileName));
    }

    [Fact]
    public void GetNameFiles_IsCaseSensitiveForExtension_AsInOriginal()
    {
        // Оригинал сравнивает расширения StringComparison.Ordinal.
        // ".MINIC" не считается расширением ".nc".
        var fs = new RamFileService();
        fs.SaveFile("a.MINIC", "1");
        fs.SaveFile("b.nc", "2");

        var result = fs.GetNameFiles(new TestConfig()).ToList();

        Assert.Contains("b.nc", result);
        Assert.DoesNotContain("a.MINIC", result);
    }

    [Fact]
    public void GetNameFiles_ExcludesFilesUnderIncludePath()
    {
        var fs = new RamFileService();
        var config = new TestConfig { IncludePath = "/base/include" };
        fs.SaveFile("/base/include/header.nc", "h");
        fs.SaveFile("/base/project/main.nc", "m");

        var result = fs.GetNameFiles(config).ToList();

        Assert.DoesNotContain("/base/include/header.nc", result);
        Assert.Contains("/base/project/main.nc", result);
    }

    [Theory]
    [InlineData("/base/include")]
    [InlineData("/base/./include")]
    [InlineData("/base//include/")]
    public void GetNameFiles_IncludePath_IsNormalizedBeforeComparison(string includePath)
    {
        var fs = new RamFileService();
        fs.SaveFile("/base/include/header.nc", "h");
        fs.SaveFile("/base/project/main.nc", "m");

        var config = new TestConfig { IncludePath = includePath };
        var result = fs.GetNameFiles(config).ToList();

        Assert.DoesNotContain("/base/include/header.nc", result);
        Assert.Contains("/base/project/main.nc", result);
    }

    [Fact]
    public void GetNameFiles_IncludePath_IsCaseInsensitiveByDefault()
    {
        var fs = new RamFileService();
        var config = new TestConfig { IncludePath = "/base/include" };
        fs.SaveFile("/BASE/INCLUDE/header.nc", "h");
        fs.SaveFile("/base/project/main.nc", "m");

        var result = fs.GetNameFiles(config).ToList();

        Assert.DoesNotContain("/BASE/INCLUDE/header.nc", result);
        Assert.Contains("/base/project/main.nc", result);
    }

    [Fact]
    public void GetNameFiles_WithDefaultConfig_WorksOnEmptyService()
    {
        var fs = new RamFileService();
        Assert.Empty(fs.GetNameFiles(IProjectFilesConfig.Default));
    }

    [Fact]
    public void GetNameFiles_WithEmptyExtensions_ReturnsNothing()
    {
        var fs = new RamFileService();
        fs.SaveFile("a.nc", "1");

        var config = new TestConfig
        {
            ExtensionsNantucC = [],
            ExtensionsNanasm = [],
        };

        Assert.Empty(fs.GetNameFiles(config));
    }

    [Fact]
    public void GetNameFiles_WithNullExtensions_DoesNotThrow()
    {
        var fs = new RamFileService();
        fs.SaveFile("a.nc", "1");

        var config = new TestConfig
        {
            ExtensionsNantucC = null!,
            ExtensionsNanasm = null!,
        };

        Assert.Empty(fs.GetNameFiles(config));
    }

    [Fact]
    public void GetNameFiles_IncludePath_DoesNotMatchSiblingDirectoryWithPrefix()
    {
        var fs = new RamFileService();
        var config = new TestConfig { IncludePath = "/base/include" };
        fs.SaveFile("/base/include2/main.nc", "x"); // это НЕ в include/

        var result = fs.GetNameFiles(config).ToList();

        // Ожидается: файл должен остаться в выборке.
        // Текущая реализация исключает его - это баг.
        Assert.Contains("/base/include2/main.nc", result);
    }
}