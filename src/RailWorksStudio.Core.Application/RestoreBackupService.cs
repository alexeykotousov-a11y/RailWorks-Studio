using System;

namespace RailWorksStudio.Core.Application
{
    public class RestoreBackupService
    {
        public string CreateBackupSession()
        {
            return "RecoveryBackup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        }
    }
}
