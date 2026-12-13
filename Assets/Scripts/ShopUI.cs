using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class ShopUI : MonoBehaviour
{
    [System.Serializable]
    public class SlotView
    {
        public Button button;
        public Image background;
        public Image icon;
        public Image rarityBar;
        public TMP_Text label;
    }

    public Canvas canvas;
    public TMP_Text goldText;
    public TMP_Text infoText;
    public Button buyButton;
    public TMP_Text buyLabel;
    public Button rerollButton;
    public TMP_Text rerollLabel;
    public Button exitButton;
    public SlotView[] slots;
}
