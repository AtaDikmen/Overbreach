using System.Collections.Generic;
using UnityEngine;

namespace Combat
{
    // Local to one scene and projectile prefab. Only the firing owner broadcasts damage.
    public sealed class MinionProjectilePool
    {
        private readonly MinionProjectile        _prefab;
        private readonly Transform               _parent;
        private readonly Stack<MinionProjectile> _idle = new();
        private readonly List<MinionProjectile>  _all  = new();

        public MinionProjectilePool(MinionProjectile prefab, Transform parent)
        {
            _prefab = prefab;
            _parent = parent;
        }

        public MinionProjectile Rent(Vector3 position, Quaternion rotation)
        {
            MinionProjectile shot                = null;
            while(_idle.Count > 0 && !shot) shot = _idle.Pop();
            if(!shot)
            {
                shot = Object.Instantiate(_prefab, position, rotation, _parent);
                _all.Add(shot);
            }
            shot.transform.SetPositionAndRotation(position, rotation);
            shot.BeginFlight(this);
            return shot;
        }

        internal void Return(MinionProjectile shot)
        {
            shot.gameObject.SetActive(false);
            _idle.Push(shot);
        }

        public void RecallAll()
        {
            foreach(var shot in _all)
                if(shot != null)
                    shot.Recycle();
        }
    }
}
