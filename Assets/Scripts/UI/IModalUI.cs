namespace FarmASU.UI
{
    /// <summary>
    /// Contract for modal UI windows (Inventory, Shop, Crafting, Pause, Settings, etc.)
    /// managed centrally by UIManager.
    /// </summary>
    public interface IModalUI
    {
        string WindowId { get; }
        bool IsOpen { get; }
        void Open();
        void Close();
    }
}
