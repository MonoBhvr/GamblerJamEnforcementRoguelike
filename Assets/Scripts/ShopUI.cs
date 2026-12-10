using UnityEngine;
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
        public Text label;
    }

    public Canvas canvas;
    public Text goldText;
    public Text infoText;
    public Button buyButton;
    public Text buyLabel;
    public Button rerollButton;
    public Text rerollLabel;
    public Button exitButton;
    public SlotView[] slots;
}
