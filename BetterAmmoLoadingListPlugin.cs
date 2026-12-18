using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using BetterAmmoLoadingList.Models;
using BetterAmmoLoadingList.Patch;

namespace BetterAmmoLoadingList
{
    [BepInPlugin("katrin0522.betterammoloadinglist", "BALL - BetterAmmoLoadingList", "1.2.0")]
    [BepInDependency("com.sptushonka.core")]
    public class BetterAmmoLoadingListPlugin : BasePlugin
    {
        public static BetterAmmoLoadingListPlugin Instance { get; private set; }
        private SettingsModel _settings;
        
        public static ManualLogSource logger;
        public override void Load()
        {
            logger = Log;
            logger.LogInfo("Plugin loading...");
            
            _settings = SettingsModel.Create(Config);
            
            new CatchMenuLoadAmmoPatch().Enable();
            
            Instance = this;
            
            logger.LogInfo("Plugin successful loaded!");
        }
    }
}
