namespace DotnetWebapiPostgres.Settings
{
    /// <summary>
    /// 大頭貼上傳相關設定
    /// </summary>
    public class AvatarSettings
    {
        public const string SectionName = "AvatarSettings";

        /// <summary>
        /// 允許上傳的最大檔案大小 (bytes)，預設 5MB
        /// </summary>
        public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;

        /// <summary>
        /// 允許的副檔名 (含前置句點，全小寫)
        /// </summary>
        public List<string> AllowedExtensions { get; set; } = [".jpg", ".jpeg", ".png", ".webp"];

        /// <summary>
        /// WebP 檔案存放的相對路徑 (相對於 ContentRoot)，預設為上一層的 avatars 目錄
        /// </summary>
        public string StoragePath { get; set; } = Path.Combine("..", "avatars");

        /// <summary>
        /// 對外提供靜態檔案服務的 URL 路由前綴
        /// </summary>
        public string RequestPath { get; set; } = "/avatars";
    }
}