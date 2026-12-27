using System.Linq.Expressions;
using Bookly.Contracts;
using Bookly.Core.Data;
using Bookly.Core.Entities;
using Bookly.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace Bookly.Core.UseCases;

public sealed class ListAuthorsUseCase(BooklyDbContext dbContext, CurrentUser user) : IListAuthorsUseCase
{
    public async Task<PagedResult<AuthorDto>> ExecuteAsync(
        string? search, int skip, int take, CancellationToken cancellationToken = default)
    {
        var authors = dbContext.Authors.AsNoTracking().Where(a => a.OwnerId == user.Id);
        if (BookMapper.Clean(search)?.ToLower() is { } text)
            authors = authors.Where(a => a.Name.ToLower().Contains(text));

        var totalCount = await authors.CountAsync(cancellationToken);
        var items = await authors
            .OrderBy(a => a.Name).ThenBy(a => a.Id)
            .Skip(Math.Max(0, skip))
            .Take(Math.Clamp(take, 1, BookQuery.MaxPageSize))
            .Select(AuthorMapping.ToDto)
            .ToListAsync(cancellationToken);
        return new PagedResult<AuthorDto>(items, totalCount);
    }
}

public sealed class GetAuthorUseCase(BooklyDbContext dbContext, CurrentUser user) : IGetAuthorUseCase
{
    public Task<AuthorDto?> ExecuteAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.Authors.AsNoTracking()
            .Where(a => a.Id == id && a.OwnerId == user.Id)
            .Select(AuthorMapping.ToDto)
            .FirstOrDefaultAsync(cancellationToken);
}

public sealed class AddAuthorUseCase(IAuthorRepository repository, BooklyDbContext dbContext) : IAddAuthorUseCase
{
    public async Task<UseCaseResult<AuthorDto>> ExecuteAsync(
        AuthorInput input, CancellationToken cancellationToken = default)
    {
        if (AuthorMapping.Validate(input) is { } invalid)
            return invalid;

        var name = input.Name!.Trim();
        if (await repository.GetAuthorByNameAsync(name, cancellationToken) is not null)
            return AuthorMapping.NameTaken();

        var author = await repository.CreateAuthorAsync(new Author { Name = name }, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        return UseCaseResult.Success(new AuthorDto { Id = author.Id, Name = author.Name });
    }
}

public sealed class UpdateAuthorUseCase(IAuthorRepository repository, BooklyDbContext dbContext) : IUpdateAuthorUseCase
{
    public async Task<UseCaseResult<AuthorDto>> ExecuteAsync(
        int id, AuthorInput input, CancellationToken cancellationToken = default)
    {
        if (AuthorMapping.Validate(input) is { } invalid)
            return invalid;

        var author = await repository.GetAuthorByIdAsync(id, cancellationToken);
        if (author is null)
            return UseCaseResult.NotFound<AuthorDto>();

        var name = input.Name!.Trim();
        if (await repository.GetAuthorByNameAsync(name, cancellationToken) is { } other && other.Id != id)
            return AuthorMapping.NameTaken();

        author.Name = name;
        await dbContext.SaveChangesAsync(cancellationToken);
        return UseCaseResult.Success(
            new AuthorDto { Id = author.Id, Name = author.Name, BookCount = author.BookAuthors.Count });
    }
}

public sealed class DeleteAuthorUseCase(IAuthorRepository repository, BooklyDbContext dbContext) : IDeleteAuthorUseCase
{
    public async Task<bool> ExecuteAsync(int id, CancellationToken cancellationToken = default)
    {
        if (!await repository.DeleteAuthorAsync(id, cancellationToken))
            return false;

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class AuthorMapping
{
    public static readonly Expression<Func<Author, AuthorDto>> ToDto =
        a => new AuthorDto { Id = a.Id, Name = a.Name, BookCount = a.BookAuthors.Count };

    public static UseCaseResult<AuthorDto>? Validate(AuthorInput input)
    {
        var error = string.IsNullOrWhiteSpace(input.Name) ? "Bitte einen Namen eingeben."
            : input.Name.Trim().Length > BookLimits.AuthorName ? $"Höchstens {BookLimits.AuthorName} Zeichen."
            : null;
        return error is null
            ? null
            : UseCaseResult.Invalid<AuthorDto>(new Dictionary<string, string[]> { ["name"] = [error] });
    }

    public static UseCaseResult<AuthorDto> NameTaken() =>
        UseCaseResult.Conflict<AuthorDto>("name", "Diesen Autor gibt es bereits.");
}
