using UnityEngine;

namespace Game.Audio
{
    /// <summary>Đếm bước chân theo quãng đường đi được trên mặt phẳng ngang, nên chạy nhanh thì bước dày hơn.</summary>
    public struct StrideCounter
    {
        // Dịch chuyển lớn hơn mức này trong một frame là teleport, không phải bước đi.
        private const float TeleportDistance = 1.5f;

        private Vector3 _lastPosition;
        private float _distance;
        private bool _hasPosition;

        /// <summary>Trả về true đúng frame bàn chân chạm đất.</summary>
        public bool Tick(Vector3 position, bool isWalking, float strideLength)
        {
            Vector3 delta = position - _lastPosition;
            delta.y = 0f;
            float moved = _hasPosition ? delta.magnitude : 0f;
            _lastPosition = position;
            _hasPosition = true;

            if (!isWalking || strideLength <= 0f)
            {
                // Bước đầu tiên kêu sớm sau khi bắt đầu đi.
                _distance = strideLength * 0.6f;
                return false;
            }
            if (moved > TeleportDistance) return false;

            _distance += moved;
            if (_distance < strideLength) return false;

            _distance %= strideLength;
            return true;
        }
    }
}
