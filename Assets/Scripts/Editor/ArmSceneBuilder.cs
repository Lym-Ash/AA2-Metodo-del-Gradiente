using System;
using System.Text;
using AA2.Arm;
using AA2.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AA2.EditorTools
{
    /// <summary>
    /// Genera la escena de prueba del brazo: almacén simple, Doctor Octopus de
    /// placeholder con 4 brazos de 6 articulaciones y una cámara.
    /// Además valida que la cinemática directa propia coincida con la pinza real.
    /// Menú: AA2 ▸ Crear escena de brazos (FK)
    /// </summary>
    public static class ArmSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/AA2_Brazos.unity";

        [MenuItem("AA2/Crear escena de brazos (FK)")]
        public static void BuildAndSave()
        {
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Materials");

            Material bodyMat = GetOrCreateMaterial("DocOck_Body", new Color(0.09f, 0.15f, 0.17f), 0.35f, 0.55f, null);
            Material metalMat = GetOrCreateMaterial("DocOck_Metal", new Color(0.24f, 0.26f, 0.28f), 0.85f, 0.65f, null);
            Material jointMat = GetOrCreateMaterial("DocOck_Joint", new Color(0.95f, 0.45f, 0.08f), 0.2f, 0.6f, new Color(1f, 0.35f, 0.03f) * 2.2f);
            Material groundMat = GetOrCreateMaterial("Almacen_Suelo", new Color(0.14f, 0.14f, 0.15f), 0.05f, 0.25f, null);
            Material crateMat = GetOrCreateMaterial("Almacen_Caja", new Color(0.33f, 0.26f, 0.18f), 0.05f, 0.2f, null);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildEnvironment(groundMat, crateMat);
            OctopusArm[] arms = BuildDocOck(bodyMat, metalMat, jointMat);
            BuildCameraAndLight();

            bool ok = Verify(arms);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string msg = "[AA2] ARM SCENE " + (ok ? "OK" : "FAILED") + " — brazos=" + arms.Length +
                         ", escena=" + ScenePath;
            if (ok)
            {
                Debug.Log(msg);
            }
            else
            {
                Debug.LogError(msg);
                if (Application.isBatchMode) throw new Exception(msg);
            }
        }

        static void BuildEnvironment(Material groundMat, Material crateMat)
        {
            GameObject root = new GameObject("Almacen");

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Suelo";
            ground.transform.SetParent(root.transform, false);
            ground.transform.position = new Vector3(0f, -0.1f, 0f);
            ground.transform.localScale = new Vector3(30f, 0.2f, 30f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -5.5f : 5.5f;
                float z = (i < 2) ? 6.5f : -4.5f;
                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.name = "Pilar_" + i;
                pillar.transform.SetParent(root.transform, false);
                pillar.transform.position = new Vector3(x, 3f, z);
                pillar.transform.localScale = new Vector3(0.35f, 3f, 0.35f);
                pillar.GetComponent<MeshRenderer>().sharedMaterial = groundMat;
            }

            Vector3[] cratePositions =
            {
                new Vector3(4.2f, 0.4f, 3.2f),
                new Vector3(-4.6f, 0.4f, 2.4f),
                new Vector3(-3.9f, 1.2f, 2.8f),
                new Vector3(4.8f, 0.4f, -2.6f)
            };
            for (int i = 0; i < cratePositions.Length; i++)
            {
                GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "Caja_" + i;
                crate.transform.SetParent(root.transform, false);
                crate.transform.position = cratePositions[i];
                crate.transform.localScale = new Vector3(0.9f, 0.8f, 0.9f);
                crate.GetComponent<MeshRenderer>().sharedMaterial = crateMat;
            }
        }

        static OctopusArm[] BuildDocOck(Material bodyMat, Material metalMat, Material jointMat)
        {
            GameObject doc = new GameObject("DrOctopus");

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Cuerpo";
            body.transform.SetParent(doc.transform, false);
            body.transform.position = new Vector3(0f, 1.3f, 0f);
            body.transform.localScale = new Vector3(0.85f, 1.05f, 0.85f);
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Cabeza";
            head.transform.SetParent(doc.transform, false);
            head.transform.position = new Vector3(0f, 2.42f, 0f);
            head.transform.localScale = Vector3.one * 0.55f;
            head.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            Vector3[] basePositions =
            {
                new Vector3(0.42f, 1.92f, 0.10f),
                new Vector3(-0.42f, 1.92f, 0.10f),
                new Vector3(0.34f, 1.55f, -0.34f),
                new Vector3(-0.34f, 1.55f, -0.34f)
            };
            Vector3[] baseEulers =
            {
                new Vector3(58f, 28f, 0f),
                new Vector3(58f, -28f, 0f),
                new Vector3(72f, 152f, 0f),
                new Vector3(72f, -152f, 0f)
            };

            OctopusArm[] arms = new OctopusArm[basePositions.Length];
            for (int i = 0; i < arms.Length; i++)
            {
                GameObject armObject = new GameObject("Brazo_" + i);
                armObject.transform.SetParent(doc.transform, false);

                OctopusArm arm = armObject.AddComponent<OctopusArm>();
                arm.definition.id = "Brazo_" + i;
                arm.definition.basePosition = basePositions[i];
                arm.definition.baseEuler = baseEulers[i];
                arm.segmentMaterial = metalMat;
                arm.jointMaterial = jointMat;

                arm.Build();
                arm.SetAngles(arm.DefaultPose());
                arms[i] = arm;
            }

            GameObject demoObject = new GameObject("PoseDemo");
            ArmPoseDemo demo = demoObject.AddComponent<ArmPoseDemo>();
            demo.arms = arms;

            return arms;
        }

        static void BuildCameraAndLight()
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 55f;
            cameraObject.transform.position = new Vector3(5.6f, 3.6f, 7.6f);
            cameraObject.transform.LookAt(new Vector3(0f, 1.5f, 0.9f));

            GameObject key = new GameObject("KeyLight");
            Light keyLight = key.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.15f;
            keyLight.color = new Color(1f, 0.96f, 0.9f);
            keyLight.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            GameObject rim = new GameObject("RimLight");
            Light rimLight = rim.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.intensity = 5f;
            rimLight.range = 9f;
            rimLight.color = new Color(1f, 0.5f, 0.18f);
            rim.transform.position = new Vector3(0f, 1.2f, 2.6f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.28f);
        }

        static bool Verify(OctopusArm[] arms)
        {
            bool ok = true;
            float maxError = 0f;
            StringBuilder log = new StringBuilder();

            for (int i = 0; i < arms.Length; i++)
            {
                OctopusArm arm = arms[i];
                int joints = arm.JointCount;
                if (joints < 4 || joints > 7)
                {
                    ok = false;
                    log.AppendLine("Brazo " + i + ": " + joints + " articulaciones (fuera de 4-7)");
                }

                float error = arm.FkTipError();
                maxError = Mathf.Max(maxError, error);
                if (error > 1e-3f) ok = false;

                Vec3[] positions;
                arm.ComputeEndEffector(out positions);
                for (int j = 0; j < joints; j++)
                {
                    float expected = arm.definition.segmentLengths[j];
                    float actual = Vec3.Distance(positions[j], positions[j + 1]);
                    if (Mathf.Abs(expected - actual) > 1e-3f)
                    {
                        ok = false;
                        log.AppendLine("Brazo " + i + " segmento " + j + ": longitud " + actual + " != " + expected);
                    }
                }

                log.AppendLine("Brazo " + i + ": joints=" + joints + " errorPinza=" + error.ToString("F5"));
            }

            Debug.Log("[AA2] Verificación de brazos — error máximo=" + maxError.ToString("F5") + "\n" + log);
            return ok;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string name = System.IO.Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        static Material GetOrCreateMaterial(string name, Color color, float metallic, float smoothness, Color? emission)
        {
            string path = "Assets/Materials/" + name + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Diffuse");

            Material material = new Material(shader);
            material.name = name;
            material.color = color;
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
