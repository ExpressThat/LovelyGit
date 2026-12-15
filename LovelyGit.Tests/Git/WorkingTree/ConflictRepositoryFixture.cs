using LovelyGit.Tests.Git.RepositoryOperations;

namespace LovelyGit.Tests.Git.WorkingTree;

public sealed class ConflictRepositoryFixture
{
    internal TestRepository CreateCopy() => TestRepository.CreateConflicted();
}
