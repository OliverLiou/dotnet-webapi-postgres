using DotnetWebapiPostgres.DTOs.Responses.ChangeLog;
using DotnetWebapiPostgres.DTOs.Responses.Data;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace DotnetWebapiPostgres.Controllers
{
    /// <summary>
    /// 異動紀錄查詢。新增其他 Entity 的查詢時，比照 FindUserChangeLog 加一個端點並呼叫
    /// <see cref="IChangeLogQueryService.FindAsync{TEntity}"/> 即可，權限依各端點的 [Authorize] 控制。
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class ChangeLogController(IChangeLogQueryService changeLogQueryService) : ControllerBase
    {
        private readonly IChangeLogQueryService _changeLogQueryService = changeLogQueryService;

        [HttpGet("FindUserChangeLog/{userId}/{currentPage}/{pageSize}")]
        [SwaggerOperation(Summary = "分頁查詢使用者異動紀錄", Description = "依使用者 ID、頁碼與每頁筆數查詢完整的異動紀錄")]
        public async Task<ActionResult<PagedResult<ChangeLogEventDto>>> FindUserChangeLog(string userId, int currentPage, int pageSize)
        {
            return Ok(await _changeLogQueryService.FindAsync<User>([userId], currentPage, pageSize));
        }
    }
}
