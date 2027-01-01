namespace Game.Combat.Abilities.Effects
{
    /// <summary>
    /// VFX gắn trên nhân vật có phần kết riêng (khiên nước tan ra, rễ rút xuống đất).
    /// Nơi giữ VFX gọi Release thay cho Destroy, VFX tự rời nhân vật, chạy phần kết rồi tự hủy.
    /// </summary>
    public interface IReleasableVfx
    {
        void Release();
    }
}
