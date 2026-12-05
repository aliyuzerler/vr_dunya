using OpenSimGateway.Domain.Sessions;

namespace OpenSimGateway.Application.Sessions;

/// <summary>
/// Oturumun istemciye açık hâli (public DTO).
///
/// Gizli protokol verisi (circuit code, session key, capability URL'leri, grid
/// parolası) bu DTO'ya ve diğer herhangi bir public sözleşmeye girmez
/// (prompts/02 Görev 4). OpenSimAgentId bilinçli olarak burada yoktur; Faz 03'te
/// "avatar kimliği istemciye açık mı?" ayrıca kararlandırılacak.
/// </summary>
public sealed record AppSessionDto(
    Guid Id,
    string OpenSimGridId,
    string Status,
    string ReconnectState,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastActivityAt,
    DateTimeOffset? ClosedAt)
{
    public static AppSessionDto From(AppSession session) => new(
        session.Id,
        session.OpenSimGridId,
        session.Status.ToString(),
        session.ReconnectState.ToString(),
        session.CreatedAt,
        session.LastActivityAt,
        session.ClosedAt);
}
