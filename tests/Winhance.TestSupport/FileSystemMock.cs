using Moq;
using Winhance.Core.Features.Common.Interfaces;

namespace Winhance.TestSupport;

public static class FileSystemMock
{
    public static Mock<IFileSystemService> WithPathHelpers(this Mock<IFileSystemService> mock)
    {
        mock.Setup(f => f.CombinePath(It.IsAny<string[]>()))
            .Returns((string[] parts) => string.Join("\\", parts));
        mock.Setup(f => f.GetFileName(It.IsAny<string>()))
            .Returns((string p) => Path.GetFileName(p));
        mock.Setup(f => f.GetDirectoryName(It.IsAny<string>()))
            .Returns((string p) => Path.GetDirectoryName(p));
        return mock;
    }

    public static Mock<IFileSystemService> UseVirtualFiles(
        this Mock<IFileSystemService> mock,
        Dictionary<string, string> files)
    {
        mock.Setup(f => f.FileExists(It.IsAny<string>()))
            .Returns((string path) => files.ContainsKey(path));
        mock.Setup(f => f.ReadAllText(It.IsAny<string>()))
            .Returns((string path) => files[path]);
        mock.Setup(f => f.ReadAllTextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string path, CancellationToken _) => files[path]);
        mock.Setup(f => f.WriteAllText(It.IsAny<string>(), It.IsAny<string>()))
            .Callback<string, string>((path, content) => files[path] = content);
        mock.Setup(f => f.WriteAllTextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, CancellationToken>((path, content, _) => files[path] = content)
            .Returns(Task.CompletedTask);
        mock.Setup(f => f.MoveFileReplacing(It.IsAny<string>(), It.IsAny<string>()))
            .Callback<string, string>((src, dst) =>
            {
                if (files.Remove(src, out var content))
                    files[dst] = content;
            });
        mock.Setup(f => f.DeleteFile(It.IsAny<string>()))
            .Callback<string>(path => files.Remove(path));
        return mock;
    }
}
