using Hollow.Server.Contracts;
using Hollow.Server.Infrastructure.Data;
using Hollow.Server.Infrastructure.Data.Queries;
using Hollow.Server.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Hollow.Server.Services;

/// <summary>
/// Finds messages in the caller's conversations. A message matches when each word of the search appears somewhere
/// in its text or in the name of one of its files, in any case. Words match inside longer words too.
/// </summary>
public sealed class SearchService(HollowDbContext db)
{
    public const int MaxQueryLength = 200;
    public const int MaxWords = 10;
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 50;

    private const string LikeEscape = "\\";

    /// <summary>
    /// The newest matches, or the ones before the <paramref name="before"/> message ID. With
    /// <paramref name="conversationId"/>, only in that conversation.
    /// </summary>
    public async Task<SearchResults> SearchAsync(
        Guid userId, string? query, Guid? conversationId, Guid? before, int? limit, CancellationToken ct)
    {
        var words = (query ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (words.Count == 0 || query!.Length > MaxQueryLength)
        {
            throw new ValidationException("q", $"Use 1–{MaxQueryLength} characters.");
        }

        if (words.Count > MaxWords)
        {
            throw new ValidationException("q", $"Use at most {MaxWords} words.");
        }

        var messages = db.Messages.AsNoTracking();
        if (conversationId is { } id)
        {
            if (!await db.IsMemberAsync(id, userId, ct))
            {
                throw new NotFoundException();
            }

            messages = messages.Where(m => m.ConversationId == id);
        }
        else
        {
            messages = messages.Where(m => m.Conversation.Members.Any(member => member.UserId == userId));
        }

        foreach (var word in words)
        {
            var pattern = $"%{EscapeLike(word)}%";
            messages = messages.Where(m =>
                EF.Functions.ILike(m.Content, pattern, LikeEscape)
                || m.Attachments.Any(a => EF.Functions.ILike(a.FileName, pattern, LikeEscape)));
        }

        if (before is { } cursor)
        {
            messages = messages.Where(m => m.Id.CompareTo(cursor) < 0);
        }

        var take = Math.Clamp(limit ?? DefaultPageSize, 1, MaxPageSize);
        var found = await messages
            .OrderByDescending(m => m.Id)
            .Take(take + 1)
            .Select(MessageDto.Projection)
            .ToListAsync(ct);
        var page = found.Take(take).ToList();
        return new SearchResults(page, await db.UsersOfMessagesAsync(page, ct), found.Count > take);
    }

    /// <summary>
    /// The word as a LIKE pattern that matches only itself.
    /// </summary>
    private static string EscapeLike(string word) =>
        word.Replace(LikeEscape, LikeEscape + LikeEscape, StringComparison.Ordinal)
            .Replace("%", LikeEscape + "%", StringComparison.Ordinal)
            .Replace("_", LikeEscape + "_", StringComparison.Ordinal);
}
