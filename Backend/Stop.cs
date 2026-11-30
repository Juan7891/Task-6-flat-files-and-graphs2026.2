// Backend/Stop.cs
namespace Backend;

public enum StopKind { Pickup, Delivery }

/// <summary>One task of the route: a location plus what to do there with which package.</summary>
public readonly record struct Stop(string Location, StopKind Kind, int PackageId);

