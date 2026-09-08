using System.Linq.Expressions;
using System.Text.Json;
using AutoMapper;
using DotnetWebapiPostgres.DTOs.Responses.ChangeLog;
using DotnetWebapiPostgres.DTOs.Responses.Data;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;

namespace DotnetWebapiPostgres.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class ChangeLogController(
        IMapper mapper,
        IRepositoryService<ChangeLog> changeLogRepositoryService,
        UserManager<User> userManager,
        IAvatarUrlBuilder avatarUrlBuilder) : ControllerBase
    {
        private readonly IMapper _mapper = mapper;
        private readonly IRepositoryService<ChangeLog> _changeLogRepositoryService =
            changeLogRepositoryService;
        private readonly UserManager<User> _userManager = userManager;
        private readonly IAvatarUrlBuilder _avatarUrlBuilder = avatarUrlBuilder;

        [HttpGet("FindUserChangeLog/{userId}/{currentPage}/{pageSize}")]
        [SwaggerOperation(Summary = "分頁查詢使用者異動紀錄", Description = "依使用者 ID、頁碼與每頁筆數查詢完整的異動紀錄")]
        public async Task<ActionResult<PagedResult<ChangeLogEventDto>>> FindUserChangeLog(string userId, int currentPage, int pageSize)
        {
            var entityKeyJson = JsonSerializer.Serialize(new object[] { userId });
            Expression<Func<ChangeLog, bool>> entityIds = changeLog =>
                changeLog.ChangeLogEntries.Any(entry => entry.ChangeLogEntryRelations.Any(relation =>
                    relation.RelatedEntityName == nameof(User) &&
                    relation.RelatedEntityKeyJson == entityKeyJson));

            Expression<Func<ChangeLog, IEnumerable<ChangeLogEntry>>> include = changeLog => changeLog.ChangeLogEntries;
            Expression<Func<ChangeLogEntry, IEnumerable<ChangeLogDetail>>> thenInclude = entry => entry.ChangeLogDetails;
            Func<IQueryable<ChangeLog>, IQueryable<ChangeLog>> includeQuery = query => query.Include(include).ThenInclude(thenInclude);

            var sortColumns = new List<(string PropertyName, bool IsAscending)> { (nameof(ChangeLog.ExecuteTime), false) };
            var (items, totalCount) = await _changeLogRepositoryService.FindDataAsync(
                currentPage,
                pageSize,
                null,
                null,
                sortColumns,
                entityIds,
                includeQuery);

            var editorUserIds = items
                .Select(changeLog => changeLog.EditorUserId)
                .Distinct()
                .ToList();
            var editors = await _userManager.Users
                .AsNoTracking()
                .Where(user => editorUserIds.Contains(user.Id))
                .Select(user => new
                {
                    user.Id,
                    user.EmployeeName,
                    user.AvatarUrl
                })
                .ToDictionaryAsync(user => user.Id);

            var changeLogEvents = _mapper.Map<List<ChangeLogEventDto>>(items);
            for (var index = 0; index < items.Count; index++)
            {
                if (!editors.TryGetValue(items[index].EditorUserId, out var editor))
                {
                    continue;
                }

                changeLogEvents[index].EditorName = editor.EmployeeName;
                changeLogEvents[index].EditorAvatarUrl =
                    _avatarUrlBuilder.Build(editor.AvatarUrl);
            }

            var pagedResult = new PagedResult<ChangeLogEventDto>(changeLogEvents, totalCount);
            return Ok(pagedResult);
        }
    }
}
