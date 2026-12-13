using UnityEngine;
using UnityEngine.Events;

namespace RepoDink
{
    public class DinkUpgradeTrigger : MonoBehaviour
    {
        private ItemToggle _itemToggle;
        private ItemUpgrade _itemUpgrade;

        private void Awake()
        {
            _itemToggle = GetComponent<ItemToggle>()
                ?? GetComponentInChildren<ItemToggle>(true)
                ?? GetComponentInParent<ItemToggle>();
            _itemUpgrade = GetComponent<ItemUpgrade>()
                ?? GetComponentInChildren<ItemUpgrade>(true)
                ?? GetComponentInParent<ItemUpgrade>();

            if (_itemUpgrade != null)
            {
                _itemUpgrade.upgradeEvent = new UnityEvent();
                _itemUpgrade.upgradeEvent.AddListener(Upgrade);
            }
        }

        public void Upgrade()
        {
            if (_itemToggle == null)
            {
                DinkPlugin.Log?.LogError("DinkUpgradeTrigger: ItemToggle is null.");
                return;
            }

            PlayerAvatar player = SemiFunc.PlayerAvatarGetFromPhotonID(_itemToggle.playerTogglePhotonID);
            if (player == null)
            {
                DinkPlugin.Log?.LogError($"DinkUpgradeTrigger: Could not find PlayerAvatar for Photon ID {_itemToggle.playerTogglePhotonID}.");
                return;
            }

            if (!player.isLocal)
            {
                return;
            }

            DinkUpgradeManager.AddLevelForLocalPlayer(player);
        }
    }
}
