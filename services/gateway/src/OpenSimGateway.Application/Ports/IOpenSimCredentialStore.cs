namespace OpenSimGateway.Application.Ports;

/// <summary>
/// OpenSimulator hesap kimlik bilgileri (server-side mapping; docs/02_MIMARI.md:
/// "Kullanıcının izin verilen OpenSimulator hesabı/grid bilgisi server-side mapping
/// ile bulunur"). Değerler istemciden ASLA alınmaz; loglara yazılmaz.
/// </summary>
public sealed record OpenSimCredentials(string FirstName, string LastName, string Password);

/// <summary>
/// App kullanıcı → bağlı OpenSim hesabı eşlemesi (Faz 03).
/// Development: yapılandırmadan (DevAuth kullanıcı bloğu); üretim: hesap bağlama
/// akışı + secret manager (Faz 05+; o zamana kadar boş depo döner).
/// </summary>
public interface IOpenSimCredentialStore
{
    /// <summary>
    /// Kullanıcının bağlı OpenSim hesabını döner; bağlı hesap yoksa null.
    /// Faz 03 kısıtı: tek varsayılan grid (kayıt defteri Faz 04+).
    /// </summary>
    OpenSimCredentials? Resolve(Guid appUserId, string openSimGridId);
}
