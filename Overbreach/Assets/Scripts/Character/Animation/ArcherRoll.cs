using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace Character.Animation
{
    // Pose the humanoid after locomotion. The controller and camera stay upright.
    internal sealed class ArcherRoll
    {
        private readonly Transform    _root, _hips, _bow, _head;
        private readonly Transform[]  _joints;
        private readonly Quaternion[] _bind, _animated;
        private          Vector3      _position;
        private          bool         _posed;

        internal ArcherRoll(Animator animator, Transform bow)
        {
            Transform Joint(Bone bone) => animator.GetBoneTransform(bone);
            _root = animator.transform;
            _hips = Joint(Bone.Hips);
            _head = Joint(Bone.Head);
            _bow  = bow;
            var cape   = Joint(Bone.Chest).Find("cape_joint1");
            var cape2  = cape.Find("cape_joint2");
            var cape3  = cape2.Find("cape_joint3");
            var cape4  = cape3.Find("cape_joint4");
            var cape5  = cape4.Find("cape_joint5");
            var quiver = _hips.Find("R_coatTail_joint1");
            _joints = new[]
                      {
                          _hips, Joint(Bone.Spine), Joint(Bone.Chest), Joint(Bone.Neck), _head,
                          Joint(Bone.LeftUpperLeg), Joint(Bone.LeftLowerLeg), Joint(Bone.LeftFoot),
                          Joint(Bone.RightUpperLeg), Joint(Bone.RightLowerLeg), Joint(Bone.RightFoot),
                          Joint(Bone.LeftUpperArm), Joint(Bone.LeftLowerArm), Joint(Bone.LeftHand),
                          Joint(Bone.RightUpperArm), Joint(Bone.RightLowerArm), Joint(Bone.RightHand), bow,
                          cape, cape2, cape3, cape4, cape5, quiver
                      };
            _animated = new Quaternion[_joints.Length];
            _bind     = new Quaternion[_joints.Length];
            for(int i = 0; i < _joints.Length; ++i) _bind[i] = _joints[i].localRotation;
        }

        internal void Restore()
        {
            if(!_posed) return;
            _hips.localPosition = _position;
            for(int i = 0; i < _joints.Length; ++i) _joints[i].localRotation = _animated[i];
            _posed = false;
        }

        private void Point(int index, Vector3 direction)
        {
            var bone = _joints[index];
            var axis = _joints[index + 1].position - bone.position;
            bone.rotation = Quaternion.FromToRotation(axis, _root.rotation * direction) * bone.rotation;
        }

        internal void Sample(float t, Vector3 heading)
        {
            Restore();
            if(t <= 0 || t >= 1) return;
            _posed    = true;
            _position = _hips.localPosition;
            for(int i = 0; i < _joints.Length; ++i)
            {
                _animated[i]             = _joints[i].localRotation;
                _joints[i].localRotation = _bind[i];
            }

            float tuck  = Mathf.SmoothStep(0, 1, t / .19f) * Mathf.SmoothStep(1, 0, (t - .76f) / .24f);
            float turn  = Mathf.SmoothStep(0, 1, (t - .07f) / .84f);
            float angle = turn * 360;
            var   frame = Quaternion.LookRotation(heading) * Quaternion.Euler(angle, 0, -13 * Mathf.Sin(turn * Mathf.PI));
            // Curl the spine, stagger the knees and leave the bow hand outside the leading shoulder.
            Point(0, new Vector3(0, .93f, .36f));
            Point(1, new Vector3(0, .57f, .82f));
            Point(2, new Vector3(.06f, .17f, .98f));
            Point(3, new Vector3(0, -.26f, .95f));
            for(int side = 0; side < 2; ++side)
            {
                float sign = side == 0 ? -1 : 1;
                int   leg  = 5 + side * 3, arm = 11 + side * 3;
                Point(leg, new Vector3(.18f * sign, .28f + .12f * sign, 1));
                Point(leg + 1, new Vector3(-.08f * sign, -.72f, -.75f + sign * .12f));
                Point(arm, new Vector3(sign * .53f, -.89f, .02f));
                Point(arm + 1, new Vector3(-sign * .37f, -.53f, -.78f));
            }

            // Fold the cape around the back and keep the quiver parallel to the leading thigh.
            Point(18, new Vector3(0, -.18f, -1));
            Point(19, new Vector3(0, -.67f, -1));
            Point(20, new Vector3(0, -1, -.5f));
            Point(21, new Vector3(0, -1, .42f));
            _joints[22].rotation = Quaternion.AngleAxis(-38, _root.right) * _joints[22].rotation;
            _joints[23].rotation = Quaternion.FromToRotation(_joints[23].up, _root.forward) * _joints[23].rotation;
            _hips.rotation       = frame * Quaternion.Inverse(_root.rotation) * _hips.rotation;
            _bow.rotation        = Quaternion.LookRotation(frame * Vector3.right, frame * Vector3.up);
            float low = Mathf.Min(_hips.position.y - .18f, _head.position.y - .19f);
            for(int i = 1; i < _joints.Length; ++i)
                low = Mathf.Min(low, _joints[i].position.y - .115f);
            low = Mathf.Min(low, _joints[23].position.y - Mathf.Abs(_joints[23].up.y) * .47f - .07f);
            var center = (_hips.position + _head.position) * .5f;
            var offset = _root.position - center;
            offset.y            =  _root.position.y - low;
            _hips.position      += offset;
            _hips.localPosition =  Vector3.Lerp(_position, _hips.localPosition, tuck);
            for(int i = 0; i < _joints.Length; ++i)
                _joints[i].localRotation = Quaternion.Slerp(_animated[i], _joints[i].localRotation, tuck);
            // A sideways blend can dip one end of the bow below the planted foot.
            float tipHeight = _bow.position.y - .39f * _bow.right.y - .87f * Mathf.Abs(_bow.forward.y);
            if(tipHeight < _root.position.y)
                _hips.position += Vector3.up * (_root.position.y - tipHeight) * tuck;
        }
    }
}
