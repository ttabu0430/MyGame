using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 아이템 한 칸. 드래그 시작/드롭/우클릭을 GameUI로 넘긴다.
public class SlotView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler,
    IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public enum Kind { Inventory, RelicInput, Result, Equip }

    public Kind kind;
    public int index;
    public Image frame, icon;
    public Text label, count;
    public ItemStack Item { get; private set; }

    public void Set(ItemStack s)
    {
        Item = s;
        bool has = s != null;
        icon.enabled = frame.enabled = label.enabled = has;
        count.enabled = has && s.count > 1;
        if (!has) return;
        icon.color = s.def.color;
        frame.color = s.def.category == ItemCategory.Loot ? new Color(0.35f, 0.32f, 0.3f) : ItemDatabase.GradeColor(s.grade);
        label.text = s.def.name.Length > 4 ? s.def.name.Substring(0, 4) : s.def.name;
        count.text = s.count.ToString();
    }

    public void OnBeginDrag(PointerEventData e) { if (Item != null && kind != Kind.Result) GameUI.Instance.BeginDrag(this, e); }
    public void OnDrag(PointerEventData e) => GameUI.Instance.Drag(e);
    public void OnEndDrag(PointerEventData e) => GameUI.Instance.EndDrag();
    public void OnDrop(PointerEventData e) => GameUI.Instance.DropOn(this);
    public void OnPointerClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Right) GameUI.Instance.QuickMove(this);
        else if (e.button == PointerEventData.InputButton.Left && e.clickCount == 2) GameUI.Instance.DoubleClick(this);
    }
    public void OnPointerEnter(PointerEventData e) => GameUI.Instance.Hover(Item);
    public void OnPointerExit(PointerEventData e) => GameUI.Instance.Hover(null);
}
