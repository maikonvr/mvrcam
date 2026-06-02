namespace MVRCam.Onvif;

public sealed record DiscoveredDevice(string Address, string? Name, string? Manufacturer, string? Model);
