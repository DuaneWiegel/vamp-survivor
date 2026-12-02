// Crimson Vigil 3D: loads the Blender-made FBX models from Resources/Models, normalises them and
// hands out pooled instances.
//
// Normalisation makes the pipeline robust to FBX axis and unit settings: every model carries two
// empties, "Front" one unit in front of the feet and "Up" one unit above them. From those we work
// out the rotation and scale that put the model facing +Z, standing on +Y, at 1 unit = 1 metre.
// Materials are rebuilt from their names (C_rrggbb solid, G_rrggbb glowing, T_rrggbb translucent),
// so colours look the same whatever the importer did with them.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrimsonVigil.View
{
    public static class ModelLibrary
    {
        static readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Stack<GameObject>> pools = new Dictionary<string, Stack<GameObject>>();
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static Transform storage;
        static Shader standard;

        public static Shader Standard
        {
            get
            {
                if (!standard) standard = Shader.Find("Standard");
                return standard;
            }
        }

        static Transform Storage
        {
            get
            {
                if (!storage)
                {
                    var go = new GameObject("[Model templates]");
                    go.SetActive(false);
                    Object.DontDestroyOnLoad(go);
                    storage = go.transform;
                }
                return storage;
            }
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c);
            return c;
        }

        // ------------------------------------------------------------------ materials
        public static Material Solid(Color c, float gloss = 0.12f)
        {
            string key = "C" + ColorUtility.ToHtmlStringRGBA(c) + gloss;
            if (materials.TryGetValue(key, out var m)) return m;
            m = new Material(Standard) { name = key, enableInstancing = true };
            m.SetColor("_Color", c);
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", 0);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            materials[key] = m;
            return m;
        }

        public static Material Glow(Color c, float intensity = 1.6f)
        {
            string key = "G" + ColorUtility.ToHtmlStringRGBA(c) + intensity;
            if (materials.TryGetValue(key, out var m)) return m;
            m = new Material(Standard) { name = key, enableInstancing = true };
            m.SetColor("_Color", c);
            m.SetFloat("_Glossiness", 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            materials[key] = m;
            return m;
        }

        // Alpha-blended Standard material ("Fade" mode). Emission makes it read as ghostly light.
        public static Material Fade(Color c, float emission = 0.4f)
        {
            string key = "T" + ColorUtility.ToHtmlStringRGBA(c) + emission;
            if (materials.TryGetValue(key, out var m)) return m;
            m = new Material(Standard) { name = key, enableInstancing = true };
            m.SetFloat("_Mode", 2);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_Color", c);
            m.SetFloat("_Glossiness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * emission);
            materials[key] = m;
            return m;
        }

        // Unlit, alpha-blended, vertex-coloured: for ground decals, trails and flashes.
        public static Material Unlit(Color c, bool additive = false)
        {
            string key = (additive ? "UA" : "U") + ColorUtility.ToHtmlStringRGBA(c);
            if (materials.TryGetValue(key, out var m)) return m;
            Shader sh = additive ? Shader.Find("Legacy Shaders/Particles/Additive") : null;
            if (!sh) sh = Shader.Find("Sprites/Default");
            if (!sh) sh = Shader.Find("Unlit/Color");
            m = new Material(sh) { name = key };
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c * 0.5f);
            m.color = c;
            m.renderQueue = (int)RenderQueue.Transparent + 10;
            materials[key] = m;
            return m;
        }

        static Material FromName(Material original)
        {
            string n = original ? original.name : "";
            int sp = n.IndexOf(' ');
            if (sp > 0) n = n.Substring(0, sp);
            if (n.Length >= 8 && n[1] == '_' && (n[0] == 'C' || n[0] == 'G' || n[0] == 'T'))
            {
                var c = Hex(n.Substring(2, 6));
                switch (n[0])
                {
                    case 'G': return Glow(c);
                    case 'T': return Fade(new Color(c.r, c.g, c.b, 0.72f), 0.35f);
                    default: return Solid(c);
                }
            }
            if (original && original.HasProperty("_Color")) return Solid(original.color);
            return Solid(Color.gray);
        }

        // ------------------------------------------------------------------ templates
        static GameObject Template(string name)
        {
            if (templates.TryGetValue(name, out var t)) return t;
            var holder = new GameObject(name);
            holder.transform.SetParent(Storage, false);
            var fix = new GameObject("fix").transform;
            fix.SetParent(holder.transform, false);
            var prefab = Resources.Load<GameObject>("Models/" + name);
            if (prefab)
            {
                var inst = Object.Instantiate(prefab, fix, false);
                inst.name = "model";
                Normalise(fix, inst.transform);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    bool glowOnly = true;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        mats[i] = FromName(mats[i]);
                        if (!mats[i].name.StartsWith("G")) glowOnly = false;
                    }
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = glowOnly ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
            }
            else
            {
                Debug.LogWarning("Crimson Vigil: model '" + name + "' not found in Resources/Models. Using a placeholder. " +
                                 "Run 3d/blender/build_models.py to generate the models.");
                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.Destroy(cap.GetComponent<Collider>());
                cap.transform.SetParent(fix, false);
                cap.transform.localPosition = new Vector3(0, 1, 0);
                cap.GetComponent<Renderer>().sharedMaterial = Solid(new Color(0.6f, 0.2f, 0.3f));
                var b = new GameObject("Body").transform;
                b.SetParent(fix, false);
                cap.transform.SetParent(b, true);
            }
            templates[name] = holder;
            return holder;
        }

        static Transform FindPart(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n == name || n.StartsWith(name + ".")) return t;
            }
            return null;
        }

        static void Normalise(Transform fix, Transform model)
        {
            var front = FindPart(model, "Front");
            var up = FindPart(model, "Up");
            if (!front || !up) return;
            Vector3 o = fix.InverseTransformPoint(model.position);
            Vector3 f = fix.InverseTransformPoint(front.position) - o;
            Vector3 u = fix.InverseTransformPoint(up.position) - o;
            if (u.sqrMagnitude < 1e-8f || f.sqrMagnitude < 1e-8f) return;
            float scale = 1f / u.magnitude;
            Quaternion q = Quaternion.Inverse(Quaternion.LookRotation(f.normalized, u.normalized));
            fix.localRotation = q;
            fix.localScale = Vector3.one * scale;
            fix.localPosition = -(q * o) * scale;
        }

        // ------------------------------------------------------------------ pooling
        public static GameObject Get(string name, Transform parent)
        {
            GameObject go;
            if (pools.TryGetValue(name, out var stack) && stack.Count > 0)
            {
                go = stack.Pop();
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = Object.Instantiate(Template(name), parent, false);
                go.name = name;
                go.AddComponent<Rig>().Bind(name);
            }
            go.SetActive(true);
            return go;
        }

        public static void Release(GameObject go)
        {
            if (!go) return;
            go.SetActive(false);
            go.transform.SetParent(Storage, false);
            var rig = go.GetComponent<Rig>();
            if (rig) rig.ResetPose();
            if (!pools.TryGetValue(go.name, out var stack)) pools[go.name] = stack = new Stack<GameObject>();
            stack.Push(go);
        }

        public static void Prewarm(string name, int count, Transform parent)
        {
            var tmp = new List<GameObject>();
            for (int i = 0; i < count; i++) tmp.Add(Get(name, parent));
            foreach (var g in tmp) Release(g);
        }

        public static Transform Part(GameObject go, string name) => FindPart(go.transform, name);
    }
}
