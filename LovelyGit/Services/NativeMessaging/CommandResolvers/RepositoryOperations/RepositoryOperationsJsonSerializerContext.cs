using System.Text.Json.Serialization;
using ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser.Operations;
using ExpressThat.LovelyGit.Services.NativeMessaging.Commands;

namespace ExpressThat.LovelyGit.Services.NativeMessaging.CommandResolvers.RepositoryOperations;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(GitRepositoryOperationKind))]
[JsonSerializable(typeof(RepositoryOperationCommandResponse))]
[JsonSerializable(typeof(GetRepositoryOperationStateCommandArguments))]
[JsonSerializable(typeof(RepositoryOperationCommandArguments))]
[JsonSerializable(typeof(RepositoryOperationStateResponse))]
[JsonSerializable(typeof(CommandResponse<RepositoryOperationCommandResponse>))]
[JsonSerializable(typeof(CommandResponse<RepositoryOperationStateResponse>))]
[JsonSerializable(typeof(CommandResponse<EmptyCommandArguments>))]
internal partial class RepositoryOperationsJsonSerializerContext : JsonSerializerContext;
