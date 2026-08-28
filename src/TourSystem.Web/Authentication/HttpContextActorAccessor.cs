using System.Globalization;
using System.Net.Sockets;
using System.Security.Claims;
using TourSystem.Application.Auditing;
using TourSystem.Application.Identity;

namespace TourSystem.Web.Authentication;

/// <summary>
/// Chi sta agendo, letto dalla richiesta HTTP. È l'unico punto in cui l'audit
/// tocca ASP.NET: al di sotto, Infrastructure non sa che esistano le richieste.
/// </summary>
internal sealed class HttpContextActorAccessor(IHttpContextAccessor accessor) : ICurrentActorAccessor
{
    public AuditActor Current
    {
        get
        {
            var http = accessor.HttpContext;
            if (http is null)
            {
                // Fuori da una richiesta: job in background, avvio, riga di comando.
                return AuditActor.System;
            }

            var vid = int.TryParse(
                http.User.FindFirstValue(IvaoClaimTypes.Subject),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsed)
                ? parsed
                : (int?)null;

            return new AuditActor(vid, ToBytes(http.Connection.RemoteIpAddress));
        }
    }

    /// <summary>
    /// La colonna è <c>VARBINARY(16)</c>: 4 byte per IPv4, 16 per IPv6. Un
    /// indirizzo IPv4 che arriva mappato su IPv6 — è quello che fa Kestrel in
    /// dual stack, <c>::ffff:81.x.x.x</c> — si riporta a IPv4, altrimenti lo
    /// stesso client comparirebbe con due indirizzi diversi a seconda del
    /// socket, e le ricerche per IP non tornerebbero.
    /// </summary>
    private static byte[]? ToBytes(System.Net.IPAddress? address)
    {
        if (address is null)
        {
            return null;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.GetAddressBytes();
    }
}
