<div align="center">

# Oliver DotNet Web API PostgreSQL Template
*基於 .NET 10 與 PostgreSQL 的企業級後端 API 開發樣板*

[特色功能](#特色功能) • [快速開始](#快速開始) • [專案架構](#專案架構) • [核心機制](#核心機制) • [API 端點說明](#api-端點說明) • [範本安裝](#範本安裝)

⭐ 如果這個樣板對您的開發有幫助，歡迎給予本專案一個 Star！

</div>

---

此專案為一個功能完整、開箱即用的 **ASP.NET Core Web API 開發樣板 (Template)**。整合了 PostgreSQL 資料庫、JWT 與 AD 雙重身份驗證、自動稽核日誌 (Audit Log) 機制，並預先配置好常用的開發工具與中介軟體，協助開發者快速啟動並規範化新的 Web API 專案。

## 特色功能

- ⚡ **現代化架構**：採用最新 .NET 10.0 (C# 13) 開發，基於依賴注入 (DI) 設計，並實作 Generic Repository 模式。
- 🔑 **雙重身份驗證**：支援標準 JWT Token (具備 Access/Refresh Token 機制) 與 Windows Active Directory (LDAP) 登入驗證。
- 📝 **交易級稽核日誌 (Audit Trail)**：內建 Generic Repository 與自動 Log 紀錄機制，在資料新增、更新、刪除時，自動於同一個資料庫交易中寫入變更稽核軌跡。
- 🛡️ **安全與強健性**：整合全域例外處理器 (`GlobalExceptionHandler`)、客製化 Claims 轉換、並原生支援跨來源資源共用 (CORS) 安全策略。
- 📖 **API 可視化**：完整整合 Swagger / OpenAPI (Swashbuckle)，預先設定好 JWT Bearer 安全定義與 XML 註解支援，便於前端對接與測試。

## 快速開始

### 1. 取得專案原始碼 (Git Clone)
首先，將本專案複製到您的本地端：
```bash
git clone https://github.com/OliverLiou/dotnet-webapi-postgres.git
cd dotnet-webapi-postgres
```

### 2. 設定環境參數
複製專案中的 `appsettings.template.jsonc` 檔案，並重新命名為 `appsettings.json`：
```bash
cp appsettings.template.jsonc appsettings.json
```
然後編輯 `appsettings.json`，根據您的環境設定以下內容：
- **ConnectionStrings**: 設定 PostgreSQL 資料庫連線字串。
- **JwtSettings**: 設定密鑰（SecretKey，至少 256-bit）、發行者（Issuer）與受眾（Audience）。
- **LdapSettings**: 若需要使用 AD 登入驗證，設定 AD 伺服器與服務帳號。

### 3. 進行資料庫遷移 (EF Core Migrations)
確保您的電腦上已安裝 `dotnet-ef` 工具。在專案目錄下執行以下指令以套用資料庫 Schema：
```bash
dotnet ef database update
```

### 4. 啟動服務
執行專案：
```bash
dotnet run
```
專案預設會在 `https://localhost:7151` 與 `http://localhost:5001` 啟動。您可以開啟瀏覽器存取以下位址以查看 Swagger 互動式 API 文件：
- **Swagger UI**: `https://localhost:7151/swagger`

## 專案架構

本專案遵循清晰的分層設計：

```text
├── .template.config/     # dotnet new 範本設定檔
├── Controllers/          # API 控制器層 (處理 HTTP 請求)
├── DTOs/                 # 資料傳輸物件層 (Requests / Responses)
├── Interfaces/           # 介面定義層 (Repository 與 Service 契約)
├── Middlewares/          # 中介軟體層 (全域異常捕獲、Claims 轉換)
├── Migrations/           # Entity Framework Core 資料庫遷移檔案
├── Models/               # 資料實體與 DbContext 
│   ├── Context/          # Database Context (TemplateContext)
│   ├── Entities/         # 資料庫 Table 實體 (User, Role, Table1 等)
│   └── EntityLogs/       # 稽核日誌實體 (UserLog, Table1Log 等)
├── Properties/           # 專案執行檔與 Port 連接埠配置
├── Services/             # 業務邏輯與服務層 (Auth, User, JWT 等)
├── Settings/             # 系統強型別配置類別 (JwtSettings, LdapSettings)
├── AutoMapping.cs        # AutoMapper 物件映射設定檔
├── Program.cs            # 應用程式啟動點與服務容器註冊中心
└── DotnetWebapiPostgres.csproj # .NET 專案檔
```

## 核心機制

### 自動稽核日誌 (Audit Log)
為確保資料異動的安全與可追溯性，樣板設計了**泛型稽核日誌機制**：
1. **日誌約束介面**：所有日誌類別需實作 `ILogInterface`，用以規範 `EditorName` (異動者)、`ExecuteTime` (執行時間) 與 `MethodName` (操作類型)。
2. **Repository 攔截**：透過實作 `IRepositoryService<T, TLog>` 的 `RepositoryService`。當呼叫 `SaveSingleDataAsync`、`SaveMultipleDataAsync` 或 `DeleteSingleDataAsync` 時，系統會在**同一個資料庫交易 (Transaction) 內**：
   - 執行業務資料的寫入/修改/刪除。
   - 自動透過 AutoMapper 將變更後的 Entity 對應轉換成 `TLog` 稽核實體並寫入日誌表。
   - 確保兩者同時成功或失敗（Atomicity）。

> [!IMPORTANT]
> 進行任何資料寫入操作時，必須傳入 `editorName` 以利系統準確追蹤異動者身分。

## API 端點說明

專案內建三大核心控制器，提供基礎的身分驗證與資料範例：

### 1. 身分驗證模組 (`AuthController`)
- **`POST /api/Auth/Login`**: 提供一般使用者帳號密碼登入，成功後核發 JWT Access Token (預設 2 小時) 與 Refresh Token (預設 24 小時)。
- **`POST /api/Auth/AdLogin`**: 整合 Windows AD 登入驗證。當驗證通過且本地資料庫無此帳號時，系統會自動建立使用者資訊。
- **`POST /api/Auth/RefreshToken`**: 使用 Refresh Token 換發新的 Access Token。
- **`GET /api/Auth/UserProfile`**: 取得目前登入使用者的個人資料與角色清單（需 Bearer 認證）。

### 2. 使用者管理模組 (`UserController`)
- **`GET /api/User/FindUsers/{currentPage}/{pageSize}`**: 分頁搜尋與過濾已啟用的使用者列表。
- **`PUT /api/User/UpdateUser/{userId}`**: 更新使用者的個人基本欄位。
- **`PUT /api/User/UpdateUserRoles/{userId}`**: 分配與修改使用者的角色權限。
  > [!WARNING]
  > 此 API 具有權限保護，僅限擁有 `Admin` 角色的帳號能夠呼叫。

### 3. 資料展示模組 (`DataController`)
- 展示如何使用 `IRepositoryService` 對自訂實體（如 `Table1`）進行常見的資料維護。
- **`GET /api/Data/GetTable1/{table1Id}`**: 取得單筆資料。
- **`GET /api/Data/GetTable1s`**: 取得全數資料.
- **`GET /api/Data/FindTable1/{currentPage}/{pageSize}`**: 分頁並帶條件排序查詢。
- **`POST /api/Data/Table1SingleSave`**: 新增或更新單筆資料。
- **`POST /api/Data/Table1MutipleSave`**: 批次新增或更新多筆資料。
- **`DELETE /api/Data/DeleteTable1Data`**: 刪除指定資料。

## 範本安裝

此專案已配置為 `dotnet new` 專案樣板，方便您在本地端快速將本專案註冊為一個可重複使用的 API 開發範本。

### 1. 將樣板安裝至本地 .NET SDK
請於此專案的根目錄下，開啟終端機並執行以下命令：
```bash
dotnet new install .
```
安裝成功後，可以在範本清單中看到 `oliver-webapi-postgres` 範本。

> [!NOTE]
> 若未來需要解除安裝本樣板，可執行以下指令：
> ```bash
> dotnet new uninstall .
> ```

### 2. 使用樣板建立新專案
在您想要建立專案的目標目錄下，執行：
```bash
dotnet new oliver-webapi-postgres -n YourProjectName
```
此命令會自動以您的專案名稱替換所有的命名空間（Namespace）與專案檔名。
