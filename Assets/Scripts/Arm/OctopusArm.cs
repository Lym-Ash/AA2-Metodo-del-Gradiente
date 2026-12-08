using AA2.Core;
using AA2.Kinematics;
using UnityEngine;

namespace AA2.Arm
{
    /// <summary>
    /// Brazo mecánico procedural de N articulaciones.
    ///
    /// Construye la jerarquía visual (base → bisagras → cápsulas → pinza) y mantiene
    /// los ángulos articulares. La cinemática directa se calcula con la librería
    /// propia (Mat4/Vec3) y debe coincidir con la posición real de la pinza:
    /// esa igualdad es la que verifica el editor.
    /// </summary>
    [DisallowMultipleComponent]
    public class OctopusArm : MonoBehaviour
    {
        public ArmDefinition definition = new ArmDefinition();

        [Header("Materiales")]
        public Material segmentMaterial;
        public Material jointMaterial;

        Transform[] _hinges;
        Transform _tip;
        float[] _angles;
        bool _built;

        public int JointCount
        {
            get { return definition.JointCount; }
        }

        public float[] Angles
        {
            get { return _angles; }
        }

        public Transform Tip
        {
            get { return _tip; }
        }

        void Awake()
        {
            Build();
            SetAngles(DefaultPose());
        }

        /// <summary>Ángulos iniciales: todos suaves y positivos, con un pequeño rizo.</summary>
        public float[] DefaultPose()
        {
            float[] pose = new float[JointCount];
            for (int i = 0; i < pose.Length; i++)
            {
                pose[i] = definition.initialAngleDeg * (1f + 0.25f * i);
            }
            return pose;
        }

        /// <summary>Crea toda la jerarquía visual. Se puede llamar desde el editor.</summary>
        public void Build()
        {
            ClearChildren();

            Transform baseTransform = new GameObject("Base").transform;
            baseTransform.SetParent(transform, false);
            baseTransform.localPosition = definition.basePosition;
            baseTransform.localRotation = Quaternion.Euler(definition.baseEuler);

            int n = JointCount;
            _hinges = new Transform[n];
            _angles = new float[n];

            Transform parent = baseTransform;
            for (int i = 0; i < n; i++)
            {
                float length = definition.segmentLengths[i];
                float radius = definition.SegmentRadius(i);

                Transform hinge = new GameObject("Joint_" + i).transform;
                hinge.SetParent(parent, false);
                hinge.localPosition = i == 0 ? Vector3.zero : new Vector3(0f, definition.segmentLengths[i - 1], 0f);
                hinge.localRotation = Quaternion.identity;
                _hinges[i] = hinge;

                GameObject segment = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                segment.name = "Segment_" + i;
                segment.transform.SetParent(hinge, false);
                segment.transform.localPosition = new Vector3(0f, length * 0.5f, 0f);
                segment.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
                StripCollider(segment);
                Paint(segment, segmentMaterial);

                GameObject joint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                joint.name = "JointBall_" + i;
                joint.transform.SetParent(hinge, false);
                joint.transform.localScale = Vector3.one * (radius * 2.1f);
                StripCollider(joint);
                Paint(joint, jointMaterial);

                parent = hinge;
            }

            _tip = new GameObject("Tip").transform;
            _tip.SetParent(parent, false);
            _tip.localPosition = new Vector3(0f, definition.segmentLengths[n - 1], 0f);

            BuildPincer(_tip, definition.SegmentRadius(n - 1) * 0.9f);

            _built = true;
        }

        /// <summary>Fija los ángulos (los recorta a los límites) y actualiza la jerarquía.</summary>
        public void SetAngles(float[] angles)
        {
            if (!_built) Build();
            for (int i = 0; i < _hinges.Length; i++)
            {
                float raw = (angles != null && i < angles.Length) ? angles[i] : 0f;
                _angles[i] = definition.ClampAngle(raw);
                _hinges[i].localRotation = Quaternion.AngleAxis(_angles[i], Vector3.forward);
            }
        }

        /// <summary>
        /// Cinemática directa propia: M = base · Rz(θ0) · T(l0) · Rz(θ1) · T(l1) …
        /// Devuelve la matriz del extremo y rellena las posiciones de cada articulación.
        /// </summary>
        public Mat4 ComputeEndEffector(out Vec3[] jointPositions)
        {
            int n = JointCount;
            jointPositions = new Vec3[n + 1];

            Mat4 parentPose = Mat4.FromPositionRotation(
                Vec3.FromUnity(transform.position),
                transform.rotation);

            Mat4 m = parentPose * Mat4.FromPositionRotation(
                Vec3.FromUnity(definition.basePosition),
                Quaternion.Euler(definition.baseEuler));

            jointPositions[0] = m.T;

            for (int i = 0; i < n; i++)
            {
                float angle = (_angles != null && i < _angles.Length) ? _angles[i] : 0f;
                m = m * Mat4.RotZ(angle * MathUtil.Deg2Rad);
                m = m * Mat4.Translate(0f, definition.segmentLengths[i], 0f);
                jointPositions[i + 1] = m.T;
            }

            return m;
        }

        public Vec3 EndEffector
        {
            get
            {
                Vec3[] unused;
                return ComputeEndEffector(out unused).T;
            }
        }

        /// <summary>Error entre la FK propia y la posición real de la pinza (para validación).</summary>
        public float FkTipError()
        {
            Vec3[] joints;
            Vec3 fk = ComputeEndEffector(out joints).T;
            return Vec3.Distance(fk, Vec3.FromUnity(_tip.position));
        }

        void BuildPincer(Transform parent, float radius)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject jaw = GameObject.CreatePrimitive(PrimitiveType.Cube);
                jaw.name = side < 0 ? "Pincer_A" : "Pincer_B";
                jaw.transform.SetParent(parent, false);
                jaw.transform.localPosition = new Vector3(0f, 0.06f, side * radius * 0.55f);
                jaw.transform.localRotation = Quaternion.Euler(0f, 0f, side * 18f);
                jaw.transform.localScale = new Vector3(radius * 0.5f, 0.14f, radius * 0.35f);
                StripCollider(jaw);
                Paint(jaw, jointMaterial);
            }
        }

        void ClearChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Object child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            _built = false;
        }

        static void StripCollider(GameObject go)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider == null) return;
            if (Application.isPlaying) Destroy(collider);
            else DestroyImmediate(collider);
        }

        static void Paint(GameObject go, Material material)
        {
            if (material == null) return;
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sharedMaterial = material;
        }

        void OnDrawGizmos()
        {
            if (!_built || _angles == null) return;

            Vec3[] joints;
            ComputeEndEffector(out joints);

            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
            for (int i = 0; i < joints.Length - 1; i++)
            {
                Gizmos.DrawLine(joints[i].ToUnity(), joints[i + 1].ToUnity());
            }

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(joints[joints.Length - 1].ToUnity(), 0.12f);
        }
    }
}
