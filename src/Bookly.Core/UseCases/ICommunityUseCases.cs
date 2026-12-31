using Bookly.Contracts;

namespace Bookly.Core.UseCases;

/// <summary>Das eigene Konto: Name, Standort, Hinweise auf Neues.</summary>
public interface IProfileUseCase
{
    Task<ProfileDto> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Ein leerer Name macht den Benutzer für andere unsichtbar.</summary>
    Task<UseCaseResult<ProfileDto>> UpdateAsync(ProfileInput input, CancellationToken cancellationToken = default);

    Task<UseCaseResult<ProfileDto>> SetLocationAsync(LocationInput input, CancellationToken cancellationToken = default);
    Task ClearLocationAsync(CancellationToken cancellationToken = default);

    /// <summary>Legt fest, ob die Website beim nächsten Öffnen die Willkommenstour zeigt.</summary>
    Task<ProfileDto> SetWelcomeTourAsync(bool show, CancellationToken cancellationToken = default);

    Task<UseCaseResult<IReadOnlyList<PlaceDto>>> FindPlacesAsync(string? search, CancellationToken cancellationToken = default);
}

/// <summary>Veröffentlichte Bücher, die eigenen und die der anderen.</summary>
public interface ISharedBooksUseCase
{
    Task<VisibilityResult> PublishAllAsync(bool isPublished, CancellationToken cancellationToken = default);
    Task<UseCaseResult<PagedResult<SharedBookDto>>> FindNearbyAsync(NearbyQuery query, CancellationToken cancellationToken = default);
    Task<SharedBookDto?> GetAsync(int id, CancellationToken cancellationToken = default);
    Task<UseCaseResult<PagedResult<SharedBookDto>>> ListOfPersonAsync(
        int personId, SharedBookQuery query, CancellationToken cancellationToken = default);
}

/// <summary>Bücher aus der Umgebung, die zum eigenen Geschmack oder zur Merkliste passen.</summary>
public interface IRecommendBooksUseCase
{
    Task<UseCaseResult<PagedResult<RecommendationDto>>> ExecuteAsync(
        RecommendationQuery query, CancellationToken cancellationToken = default);
}

public interface IPeopleUseCase
{
    Task<UseCaseResult<PagedResult<PersonDto>>> FindAsync(
        string? search, int skip, int take, CancellationToken cancellationToken = default);
    Task<PersonDto?> GetAsync(int id, CancellationToken cancellationToken = default);
}

public interface IFriendsUseCase
{
    /// <summary>Freunde und offene Anfragen in beide Richtungen.</summary>
    Task<IReadOnlyList<PersonDto>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Stellt eine Anfrage oder nimmt die der anderen Person an.</summary>
    Task<UseCaseResult<PersonDto>> AddAsync(int personId, CancellationToken cancellationToken = default);

    /// <summary>Beendet die Freundschaft, lehnt eine Anfrage ab oder zieht die eigene zurück.</summary>
    Task<bool> RemoveAsync(int personId, CancellationToken cancellationToken = default);
}

/// <summary>Die persönliche Sperrliste. Eine Sperre macht beide füreinander unsichtbar.</summary>
public interface IBlocksUseCase
{
    Task<IReadOnlyList<BlockedPersonDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<BlockedPersonDto?> AddAsync(int personId, CancellationToken cancellationToken = default);
    Task<bool> RemoveAsync(int personId, CancellationToken cancellationToken = default);
}

public interface IReportPersonUseCase
{
    Task<UseCaseResult<ReportReceipt>> ExecuteAsync(int personId, ReportInput input, CancellationToken cancellationToken = default);
}

/// <summary>Meldungen bearbeiten. Für alle außer dem Betreiber gibt es hier nichts zu finden.</summary>
public interface IModerationUseCase
{
    Task<IReadOnlyList<ReportDto>?> ListReportsAsync(CancellationToken cancellationToken = default);
    Task<bool> CloseReportAsync(int reportId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SuspendedPersonDto>?> ListSuspendedAsync(CancellationToken cancellationToken = default);
    Task<SuspendedPersonDto?> SuspendAsync(int personId, CancellationToken cancellationToken = default);
    Task<bool> ReinstateAsync(int personId, CancellationToken cancellationToken = default);
}

public interface IChatUseCase
{
    Task<IReadOnlyList<ConversationDto>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Neueste Nachricht zuerst. Null, wenn es die Person nicht gibt.</summary>
    Task<PagedResult<MessageDto>?> ReadAsync(int personId, int skip, int take, CancellationToken cancellationToken = default);
    Task<UseCaseResult<MessageDto>> SendAsync(int personId, MessageInput input, CancellationToken cancellationToken = default);
    Task<MarkedAsRead?> MarkAsReadAsync(int personId, CancellationToken cancellationToken = default);
}
