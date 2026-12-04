using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Inventory/Item Data")]
public class ItemData : ScriptableObject
{
    [Header("Thông tin vật phẩm")]
    public string itemName = "Tên vật phẩm";

    [TextArea(3, 6)]
    public string description = "Mô tả chi tiết và công dụng của vật phẩm...";

    [Header("Hình ảnh")]
    public Sprite icon;             // Icon hiển thị trong ô túi đồ
    public Texture previewTexture;  // (Tùy chọn) Ảnh chụp 3D rõ nét để xem chi tiết
}