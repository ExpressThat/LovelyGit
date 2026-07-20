using ExpressThat.LovelyGit.Services.Dialogs;

namespace LovelyGit.Tests.Dialogs;

public sealed class InfiniFrameSaveFilePickerTests
{
    [Theory]
    [InlineData("patch", "Patch files")]
    [InlineData("ZIP", "Archive files")]
    [InlineData("tar", "Archive files")]
    [InlineData("txt", "Files")]
    public void GetFilterLabel_DescribesTheSelectedFileType(
        string extension,
        string expected)
    {
        Assert.Equal(expected, InfiniFrameSaveFilePicker.GetFilterLabel([extension]));
    }

    [Fact]
    public void GetDefaultDirectory_ReturnsAnExistingFolder()
    {
        var directory = InfiniFrameSaveFilePicker.GetDefaultDirectory();

        Assert.True(Path.IsPathFullyQualified(directory));
        Assert.True(Directory.Exists(directory));
    }

    [Fact]
    public async Task Pickers_PreCancelledDoNotRequireAWindow()
    {
        var provider = new InfiniFrameWindowProvider();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new InfiniFrameSaveFilePicker(provider).PickSaveFileAsync(
                "Save", "file.patch", ["patch"], cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new InfiniFrameOpenFilePicker(provider).PickOpenFileAsync(
                "Open", ["patch"], cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new InfiniFrameFolderPicker(provider).PickFolderAsync(cancellation.Token));
    }
}
