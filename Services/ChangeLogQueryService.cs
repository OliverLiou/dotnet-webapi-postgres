using System.Text.Json;
using DotnetWebapiPostgres.DTOs.Responses.ChangeLog;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Context;
using Microsoft.EntityFrameworkCore;

namespace DotnetWebapiPostgres.Services;

/// <summary>
/// 依 EntityId（含複合主鍵）查詢異動歷史，並提供跨表追蹤。
/// </summary>
public sealed class ChangeLogQueryService(TemplateContext context) : IChangeLogQueryService
{
    private readonly TemplateContext _context = context;

    public async Task<ChangeLogHistoryDto> GetHistoryAsync(
        string entityName,
        object[] entityKey)
    {
        var entityKeyJson = JsonSerializer.Serialize(entityKey);

        var entries = await _context.ChangeLogEntry
            .AsNoTracking()
            .Where(entry => entry.EntityName == entityName
                && entry.EntityKeyJson == entityKeyJson)
            .OrderBy(entry => entry.ExecuteTime)
            .ThenBy(entry => entry.ChangeLogEntryId)
            .ToListAsync();

        var changeLogIds = entries
            .Select(entry => entry.ChangeLogId)
            .Distinct()
            .ToList();

        var changeLogs = await _context.ChangeLog
            .AsNoTracking()
            .Where(log => changeLogIds.Contains(log.ChangeLogId))
            .ToDictionaryAsync(log => log.ChangeLogId);

        var entryIds = entries
            .Select(entry => entry.ChangeLogEntryId)
            .ToList();

        var details = await _context.ChangeLogDetail
            .AsNoTracking()
            .Where(detail => entryIds.Contains(detail.ChangeLogEntryId))
            .ToListAsync();

        var relatedEntries = await _context.ChangeLogEntry
            .AsNoTracking()
            .Where(entry => changeLogIds.Contains(entry.ChangeLogId)
                && !entryIds.Contains(entry.ChangeLogEntryId))
            .ToListAsync();

        var detailsByEntry = details
            .GroupBy(detail => detail.ChangeLogEntryId)
            .ToDictionary(group => group.Key, group => group.ToList());

        var result = new ChangeLogHistoryDto();
        foreach (var entry in entries)
        {
            var changeLog = changeLogs[entry.ChangeLogId];
            var entryDetails = detailsByEntry.TryGetValue(entry.ChangeLogEntryId, out var list)
                ? list
                : [];

            result.Entries.Add(new ChangeLogEntryDto
            {
                EditorName = changeLog.EditorName,
                ExecuteTime = entry.ExecuteTime,
                Action = entry.Action,
                FieldChanges = entryDetails
                    .Select(detail => new FieldChangeDto
                    {
                        FieldName = detail.FieldName,
                        OldValue = detail.OldValue,
                        NewValue = detail.NewValue
                    })
                    .ToList(),
                RelatedTables = relatedEntries
                    .Where(related => related.ChangeLogId == entry.ChangeLogId)
                    .Select(related => new RelatedTableDto
                    {
                        EntityName = related.EntityName,
                        EntityKey = related.EntityKeyJson,
                        Action = related.Action,
                        FieldCount = detailsByEntry
                            .TryGetValue(related.ChangeLogEntryId, out var relatedDetails)
                            ? relatedDetails.Count
                            : 0
                    })
                    .ToList()
            });
        }

        return result;
    }
}
