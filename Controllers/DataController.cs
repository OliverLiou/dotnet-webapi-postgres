using System;
using System.Collections.Generic;
using AutoMapper;
using DotnetWebapiPostgres.DTOs.Requests.Data;
using DotnetWebapiPostgres.DTOs.Responses.Data;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using System.Security.Claims;
using System.Linq.Expressions;

namespace DotnetWebapiPostgres.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class DataController(
        IMapper mapper,
        IRepositoryService<Table1, Table1ChangeLog, Table1ChangeLogDetail> table1RepositoryService) : ControllerBase
    {
        private readonly IRepositoryService<Table1, Table1ChangeLog, Table1ChangeLogDetail>
            _table1RepositoryService = table1RepositoryService;
        private readonly IMapper _mapper = mapper;

        #region Table1 APIs
        [HttpGet("GetTable1/{table1Id}")]
        [SwaggerOperation(Summary = "取得單筆 Table1", Description = "依據 Table1 ID 取得指定的 Table1 資料")]
        public async Task<IActionResult> GetTable1(int table1Id)
        {
            var result = await _table1RepositoryService.GetDataWithIdAsync([table1Id], asNoTracking: true);

            return Ok(result);
        }

        [HttpPost("Table1SingleSave")]
        [SwaggerOperation(Summary = "儲存單筆 Table1", Description = "建立或更新單筆 Table1 資料")]
        public async Task<IActionResult> Table1SingleSave([FromBody] Table1Request table1Request)
        {
            var editorName = GetCurrentUserNameFromToken();

            var table1 = _mapper.Map<Table1>(table1Request);
            await _table1RepositoryService.SaveSingleDataAsync(table1, editorName);

            return Ok();
        }

        [HttpPost("Table1MutipleSave")]
        [SwaggerOperation(Summary = "儲存多筆 Table1", Description = "批次建立或更新多筆 Table1 資料")]
        public async Task<IActionResult> Table1MutipleSave([FromBody] List<Table1Request> table1Requests)
        {
            var editorName = GetCurrentUserNameFromToken();
            var table1s = _mapper.Map<List<Table1>>(table1Requests);
            await _table1RepositoryService.SaveMultipleDataAsync(table1s, editorName);
            return Ok();
        }

        [HttpDelete("DeleteTable1Data")]
        [SwaggerOperation(Summary = "刪除 Table1", Description = "依據 Table1 ID 刪除指定的 Table1 資料")]
        public async Task<IActionResult> DeleteTable1Data(int table1Id)
        {
            var editorName = GetCurrentUserNameFromToken();
            await _table1RepositoryService.DeleteSingleDataAsync([table1Id], editorName);

            return Ok();
        }

        [HttpGet("GetTable1s")]
        [SwaggerOperation(Summary = "取得所有 Table1", Description = "取得全部 Table1 資料")]
        public async Task<ActionResult<List<Table1Response>>> GetTable1s()
        {
            var allData = await _table1RepositoryService.GetAllDataAsync();
            var response = _mapper.Map<List<Table1Response>>(allData);
            return Ok(response);
        }

        [HttpGet("FindTable1/{currentPage}/{pageSize}")]
        [SwaggerOperation(Summary = "分頁查詢 Table1", Description = "依頁碼、每頁筆數與選填關鍵字分頁查詢 Table1 資料")]
        public async Task<ActionResult<PagedResult<Table1Response>>> FindTable1(int currentPage, int pageSize, string? querySearch)
        {
            var sortColumns = new List<(string PropertyName, bool IsAscending)> { ("Table1Id", true) };

            var (items, totalCount) = await _table1RepositoryService.FindDataAsync(currentPage, pageSize, querySearch, null, sortColumns);

            var table1List = _mapper.Map<List<Table1Response>>(items);
            var pagedResult = new PagedResult<Table1Response>(table1List, totalCount);
            return Ok(pagedResult);
        }
        #endregion

        /// <summary>
        /// 取得當前 JWT Token 的使用者名稱，供 RepositoryService 的 ChangeLog 紀錄使用
        /// </summary>
        private string GetCurrentUserNameFromToken()
        {
            var nameClaim = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)
                ?? throw new InvalidOperationException("JWT Token does not contain Name Claim");

            return nameClaim.Value;
        }
    }
}
