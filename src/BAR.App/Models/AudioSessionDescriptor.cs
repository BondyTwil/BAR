namespace BAR.App.Models;

public sealed record AudioSessionDescriptor(
    string SessionKey,
    string DisplayName,
    string SessionIdentifier,
    string SessionInstanceIdentifier,
    bool IsActive);
