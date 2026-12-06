namespace OpenSimGateway.Application.Ports;

/// <summary>
/// Agent kimlik dizini (Faz 14): aktif grid oturumlarında OpenSim agent UUID
/// ↔ app kullanıcı eşlemesini çözer. Moderasyon filtreleri (chat görünürlüğü,
/// arkadaşlık teklifi denetimi) bu eşlemeye ihtiyaç duyar — LMV olayları
/// yalnız agent UUID taşır.
/// </summary>
public interface IAgentDirectory
{
    /// <summary>Agent UUID'si aktif bir oturuma aitse o kullanıcının kimliği; değilse null.</summary>
    Guid? FindAppUserIdByAgentId(Guid openSimAgentId);

    /// <summary>Oturumun sahibi kullanıcı kimliği (oturum yoksa null).</summary>
    Guid? FindAppUserIdBySessionId(Guid sessionId);
}
