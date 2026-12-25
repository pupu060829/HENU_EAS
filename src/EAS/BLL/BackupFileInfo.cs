using System;

namespace EAS.BLL
{
    /// <summary>备份文件信息：BLL 返回给界面展示的只读视图（不含任何文件系统或 SQL 逻辑）。</summary>
    public class BackupFileInfo
    {
        public string FileName { get; set; }
        public string FullPath { get; set; }
        public long   Size     { get; set; }
        public DateTime CreateTime { get; set; }
        public string Engine   { get; set; } // mysqldump / 内置导出

        public string SizeText
        {
            get
            {
                if (Size < 1024) return Size + " B";
                if (Size < 1024 * 1024) return (Size / 1024.0).ToString("0.0") + " KB";
                return (Size / 1024.0 / 1024.0).ToString("0.00") + " MB";
            }
        }
    }
}
