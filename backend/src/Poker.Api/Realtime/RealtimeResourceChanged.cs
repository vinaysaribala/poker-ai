namespace Poker.Api.Realtime;

public sealed record RealtimeResourceChanged(
    Guid EventId,
    Guid GroupId,
    string ResourceType,
    Guid? ResourceId,
    long GroupVersion,
    long ResourceVersion);

public sealed record RealtimeAccessChanged(Guid GroupId);
