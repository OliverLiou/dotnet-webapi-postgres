using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.EntityFrameworkCore;

namespace DotnetWebapiPostgres.Services;

/// <summary>
/// 以 AsyncLocal 提供目前操作共用的 <see cref="ChangeLog"/>，
/// 使同一商務操作中的多個 Repository 呼叫共用同一筆 ChangeLog（跨表追蹤）。
/// </summary>
public sealed class ChangeLogScope : IDisposable
{
    private static readonly AsyncLocal<ChangeLogScope?> _current = new();

    private readonly ChangeLogScope? _previous;
    private readonly ChangeLog _changeLog = new();
    private DbContext? _ownerContext;
    private string? _editorUserId;

    private ChangeLogScope(ChangeLogScope? previous)
    {
        _previous = previous;
        _current.Value = this;
    }

    /// <summary>
    /// 建立一次商務操作 scope，並產生新的共用 ChangeLog。
    /// </summary>
    public static IDisposable Begin()
    {
        var previous = _current.Value;
        return new ChangeLogScope(previous);
    }

    /// <summary>
    /// 將目前 scope 綁定至第一次有效異動所使用的 DbContext 與操作者。
    /// </summary>
    internal static ChangeLog? BindCurrent(
        DbContext context,
        string editorUserId,
        DateTime executeTime)
    {
        var scope = _current.Value;
        if (scope == null)
        {
            return null;
        }

        if (scope._ownerContext == null)
        {
            scope._ownerContext = context;
            scope._editorUserId = editorUserId;
            scope._changeLog.EditorUserId = editorUserId;
            scope._changeLog.ExecuteTime = executeTime;
            return scope._changeLog;
        }

        if (!ReferenceEquals(scope._ownerContext, context))
        {
            throw new InvalidOperationException(
                "The current ChangeLogScope cannot be used by multiple DbContext instances.");
        }

        if (!string.Equals(scope._editorUserId, editorUserId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The current ChangeLogScope cannot contain changes from multiple editors.");
        }

        return scope._changeLog;
    }

    public void Dispose()
    {
        _current.Value = _previous;
    }
}
