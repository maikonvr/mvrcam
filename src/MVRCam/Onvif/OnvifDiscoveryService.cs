using Microsoft.Extensions.Logging;

namespace MVRCam.Onvif;

/// <summary>
/// Stub de descoberta ONVIF. NAO implementado na v1.
///
/// Como implementar no futuro:
/// 1. DiscoverAsync: enviar um Probe WS-Discovery (SOAP) via UDP multicast 239.255.255.250:3702,
///    coletar respostas ProbeMatch e extrair os XAddrs (enderecos dos servicos de device).
/// 2. GetStreamUriAsync: usar o servico ONVIF Media (GetProfiles + GetStreamUri) autenticando
///    com WS-UsernameToken (digest). Considerar a lib "onvif-discovery"/"Mictlanix.DotNet.Onvif"
///    ou gerar clientes a partir dos WSDL oficiais. Tratar variacoes de fabricante.
/// </summary>
public sealed class OnvifDiscoveryService(ILogger<OnvifDiscoveryService> logger) : IOnvifDiscoveryService
{
    public Task<IReadOnlyList<DiscoveredDevice>> DiscoverAsync(CancellationToken ct = default)
    {
        logger.LogInformation("ONVIF DiscoverAsync chamado (stub - nao implementado na v1).");
        return Task.FromResult<IReadOnlyList<DiscoveredDevice>>([]);
    }

    public Task<string?> GetStreamUriAsync(string deviceAddress, string? username, string? password, CancellationToken ct = default)
    {
        logger.LogInformation("ONVIF GetStreamUriAsync chamado (stub - nao implementado na v1).");
        return Task.FromResult<string?>(null);
    }
}
