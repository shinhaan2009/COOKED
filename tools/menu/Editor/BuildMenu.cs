using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 메뉴 씬과 일시정지 프리팹을 만든다. 사본 프로젝트에서만 돌리고 결과(Assets/Menu)만 옮긴다.
//  -executeMethod BuildMenu.Run    씬, 프리팹, 빌드 목록
//  -executeMethod BuildMenu.Shots  씬과 프리팹을 그림으로 저장 (menu_shots/)
public static class BuildMenu
{
    const string Dir = "Assets/Menu/", Hud = "Assets/UI/PlayerHud/";
    static readonly Color Bone = new Color(0.92f, 0.87f, 0.78f), Red = new Color(0.80f, 0.27f, 0.18f);
    static Font font;
    static Sprite stroke, shade;

    public static void Run()
    {
        font = AssetDatabase.LoadAssetAtPath<Font>(Hud + "RozhaOne-Regular.ttf");
        stroke = AssetDatabase.LoadAssetAtPath<Sprite>(Hud + "Bar_Fill.png");
        shade = MakeShade();
        if (font == null || stroke == null || shade == null) throw new Exception("MENU missing art");
        Directory.CreateDirectory(Dir + "Resources");
        MakeScene();
        MakePause();
        EditorBuildSettings.scenes = new[] { Dir + "MainMenu.unity", "Assets/Village/WesternVillage.unity", "Assets/Restaurant/Restaurant.unity" }
            .Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("MENU done");
    }

    // 왼쪽 글자를 받쳐 주는 어둠. 잡음을 섞어 띠가 지지 않게 한다
    static Sprite MakeShade()
    {
        const int wide = 1024, high = 64;
        string path = Dir + "Shade.png";
        if (!File.Exists(path))
        {
            var random = new System.Random(1);
            var pixels = new Color32[wide * high];
            for (int i = 0; i < pixels.Length; i++)
            {
                double alpha = Math.Pow(1.0 - (i % wide) / (wide - 1.0), 1.6) * 0.86 * 255.0 + random.NextDouble() - 0.5;
                pixels[i] = new Color32(12, 7, 5, (byte)Math.Max(0.0, Math.Min(255.0, Math.Round(alpha))));
            }
            var texture = new Texture2D(wide, high, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static void MakeScene()
    {
        // 레스토랑의 빛과 가구를 그대로 쓰려고 씬을 복사한 뒤 필요 없는 것을 지운다. 원본은 저장하지 않는다
        var source = EditorSceneManager.OpenScene("Assets/Restaurant/Restaurant.unity");
        EditorSceneManager.SaveScene(source, Dir + "MainMenu.unity", true);
        var scene = EditorSceneManager.OpenScene(Dir + "MainMenu.unity");

        string[] roots = { "Main Camera", "Directional Light", "Global Volume", "Dining hall", "Lobby", "Lights", "Tomato" };
        foreach (GameObject root in scene.GetRootGameObjects())
            if (!roots.Contains(root.name)) UnityEngine.Object.DestroyImmediate(root);

        string[] props = { "Hall", "HallWall", "ChefTable_01", "Chandelier_01", "Cart_01", "DiningSet4_03", "Pendant_05", "DiningSetUsed_03", "Pendant_06", "Banquette_05", "Banquette_06", "Banquette_07", "Banquette_08", "Palm_01", "Palm_02" };
        foreach (Transform child in Children("Dining hall"))
            if (!props.Contains(child.name)) UnityEngine.Object.DestroyImmediate(child.gameObject);

        // 벽의 밝은 조명 기구가 제목보다 눈에 띄지 않게 끈다. 이 씬에서만 재질을 바꾼다
        foreach (Renderer wall in GameObject.Find("HallWall").GetComponentsInChildren<Renderer>())
        {
            Material[] skins = wall.sharedMaterials;
            Material dark = skins.FirstOrDefault(m => m != null && m.name.Contains("Walnut"));
            for (int i = 0; dark != null && i < skins.Length; i++)
                if (skins[i] != null && skins[i].name.Contains("Glow")) skins[i] = dark;
            wall.sharedMaterials = skins;
        }

        // 접시만 밝고 나머지는 문 닫은 뒤처럼 어둡다
        foreach (Transform child in Children("Lights"))
        {
            Light light = child.GetComponent<Light>();
            bool table = child.name.StartsWith("Chef table");
            if (table || light == null) continue;
            if (child.position.z < 9f || child.position.z > 24f) UnityEngine.Object.DestroyImmediate(child.gameObject);
            else light.intensity *= child.name.StartsWith("Sconce") ? 0.55f : 0.16f;
        }
        GameObject.Find("Directional Light").GetComponent<Light>().intensity = 0f;
        RenderSettings.ambientSkyColor *= 0.3f;
        RenderSettings.ambientEquatorColor *= 0.3f;
        RenderSettings.ambientGroundColor *= 0.3f;
        RenderSettings.fog = false;

        GameObject tomato = GameObject.Find("Tomato");
        foreach (var part in tomato.GetComponents<Component>().Reverse())
            if (!(part is Transform) && !(part is Animator) && !(part is TomatoFace)) Strip(tomato, part);
        if (tomato.GetComponent<TomatoFace>() == null) tomato.AddComponent<TomatoFace>();
        tomato.transform.SetPositionAndRotation(new Vector3(0f, 0.788f, 13f), Quaternion.Euler(0f, 188f, 0f));

        Camera view = Camera.main;
        foreach (MonoBehaviour script in view.GetComponents<MonoBehaviour>())
            if (!(script is UniversalAdditionalCameraData)) UnityEngine.Object.DestroyImmediate(script);
        view.transform.position = new Vector3(-0.7f, 1.36f, 10.35f);
        view.transform.rotation = Quaternion.LookRotation(new Vector3(-0.7f, 1.22f, 13f) - view.transform.position);
        view.fieldOfView = 37f;
        view.clearFlags = CameraClearFlags.SolidColor;      // 열린 문 너머가 환한 하늘로 보이지 않게
        view.backgroundColor = new Color(0.02f, 0.015f, 0.012f);
        view.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, Dir + "MenuLook.asset");
        var focus = profile.Add<DepthOfField>();
        focus.mode.Override(DepthOfFieldMode.Gaussian);
        focus.gaussianStart.Override(3.6f);
        focus.gaussianEnd.Override(9f);
        focus.gaussianMaxRadius.Override(1.1f);
        focus.highQualitySampling.Override(true);
        var edge = profile.Add<Vignette>();
        edge.intensity.Override(0.34f);
        edge.smoothness.Override(0.5f);
        foreach (VolumeComponent c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        EditorUtility.SetDirty(profile);
        var look = new GameObject("Menu look").AddComponent<Volume>();
        look.priority = 10f;
        look.sharedProfile = profile;

        var menu = NewCanvas("Main menu", 10).AddComponent<MainMenu>();
        Image left = Picture("Shade", menu.transform, shade, new Color(1f, 1f, 1f, 1f));
        Stretch(left.rectTransform);
        left.rectTransform.anchorMax = new Vector2(0.62f, 1f);

        Transform main = Page("Main page", menu.transform);
        Label("Title", main, "COOKED!!", 190, Bone, new Vector2(118f, 250f), new Vector2(1100f, 260f));
        GameObject start = Item("Start", main, "Start", new Vector2(126f, 20f), menu.StartGame);
        GameObject help = Item("Controls", main, "Controls", new Vector2(126f, -72f), menu.ShowControls);
        GameObject quit = Item("Quit", main, "Quit", new Vector2(126f, -164f), menu.Quit);
        GameObject back = Controls(menu.transform, menu.HideControls, out Transform controls);
        Wire(menu, main, controls, start, help, back, ("tomato", tomato.GetComponent<TomatoFace>()), ("startItem", start.GetComponent<MenuLine>()), ("quitItem", quit.GetComponent<MenuLine>()));

        Events(null);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void MakePause()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var root = new GameObject("PauseMenu");
        var pause = root.AddComponent<PauseMenu>();
        GameObject screen = NewCanvas("Screen", 90);
        screen.transform.SetParent(root.transform, false);
        Image dim = Picture("Dim", screen.transform, null, new Color(0.05f, 0.03f, 0.02f, 0.62f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;                           // 뒤의 화면이 눌리지 않게
        Stretch(Picture("Shade", screen.transform, shade, Color.white).rectTransform);

        Transform main = Page("Main page", screen.transform);
        Label("Title", main, "Paused", 132, Bone, new Vector2(120f, 224f), new Vector2(900f, 180f));
        GameObject resume = Item("Resume", main, "Resume", new Vector2(126f, 48f), pause.Resume);
        GameObject help = Item("Controls", main, "Controls", new Vector2(126f, -44f), pause.ShowControls);
        Item("Main menu", main, "Main menu", new Vector2(126f, -136f), pause.ToMainMenu);
        Item("Quit", main, "Quit", new Vector2(126f, -228f), pause.Quit);
        GameObject back = Controls(screen.transform, pause.HideControls, out Transform controls);
        EventSystem events = Events(root.transform);
        Wire(pause, main, controls, resume, help, back, ("screen", screen), ("events", events));
        PrefabUtility.SaveAsPrefabAsset(root, Dir + "Resources/PauseMenu.prefab");
        UnityEngine.Object.DestroyImmediate(root);
    }

    static GameObject Controls(Transform parent, UnityAction back, out Transform page)
    {
        page = Page("Controls page", parent);
        Label("Title", page, "Controls", 100, Bone, new Vector2(120f, 316f), new Vector2(900f, 140f));
        (string what, string how)[] rows =
        {
            ("Move", "WASD or arrow keys"), ("Aim", "Hold Ctrl"), ("Shoot", "Left click while aiming"),
            ("Talk", "E"), ("Smoke a cigar", "C"), ("Zoom", "Mouse wheel"), ("Pause", "Esc"),
        };
        for (int i = 0; i < rows.Length; i++)
        {
            float y = 190f - i * 58f;
            Label(rows[i].what, page, rows[i].what, 34, new Color(Bone.r, Bone.g, Bone.b, 0.68f), new Vector2(126f, y), new Vector2(300f, 50f));
            Label(rows[i].what + " key", page, rows[i].how, 34, Bone, new Vector2(420f, y), new Vector2(560f, 50f));
        }
        GameObject item = Item("Back", page, "Back", new Vector2(126f, -280f), back);
        page.gameObject.SetActive(false);
        return item;
    }

    static GameObject Item(string name, Transform parent, string words, Vector2 at, UnityAction action)
    {
        var hit = Picture(name, parent, null, Color.clear);
        hit.raycastTarget = true;
        Place(hit.rectTransform, at, new Vector2(520f, 88f));
        var button = hit.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(button.onClick, action);
        Image line = Picture("Stroke", hit.transform, stroke, Red);
        line.type = Image.Type.Filled;
        line.fillMethod = Image.FillMethod.Horizontal;
        line.fillAmount = 0f;
        Text label = Label("Label", hit.transform, words, 60, new Color(Bone.r, Bone.g, Bone.b, 0.62f), Vector2.zero, new Vector2(520f, 88f));
        Place(line.rectTransform, new Vector2(16f, -36f), new Vector2(label.preferredWidth + 6f, 12f));
        Set(hit.gameObject.AddComponent<MenuLine>(), ("label", label), ("stroke", line));
        return hit.gameObject;
    }

    static GameObject NewCanvas(string name, int order)
    {
        var canvas = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = 5 }.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas.gameObject;
    }

    static Transform Page(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)) { layer = 5 }.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Stretch(rect);
        return rect;
    }

    static Image Picture(string name, Transform parent, Sprite sprite, Color color)
    {
        var image = new GameObject(name, typeof(Image)) { layer = 5 }.GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static Text Label(string name, Transform parent, string words, int size, Color color, Vector2 at, Vector2 area)
    {
        var text = new GameObject(name, typeof(Text)) { layer = 5 }.GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.font = font;
        text.text = words;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        Place(text.rectTransform, at, area);
        return text;
    }

    // 왼쪽 가운데를 기준으로 놓는다
    static void Place(RectTransform rect, Vector2 at, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = at;
        rect.sizeDelta = size;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static EventSystem Events(Transform parent)
    {
        var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        events.transform.SetParent(parent, false);
        return events.GetComponent<EventSystem>();
    }

    static Transform[] Children(string root) => GameObject.Find(root).transform.Cast<Transform>().ToArray();

    // 다른 컴포넌트가 필요로 하는 것은 그것을 지운 뒤에야 지워진다
    static void Strip(GameObject from, Component part)
    {
        if (part == null) return;
        Type type = part.GetType();
        foreach (var other in from.GetComponents<Component>())
            if (other != null && other != part && other.GetType().GetCustomAttributes(typeof(RequireComponent), true).Cast<RequireComponent>()
                .Any(r => new[] { r.m_Type0, r.m_Type1, r.m_Type2 }.Any(t => t != null && t.IsAssignableFrom(type)))) Strip(from, other);
        UnityEngine.Object.DestroyImmediate(part);
    }

    static void Wire(MenuPages menu, Transform main, Transform controls, GameObject first, GameObject help, GameObject back, params (string, UnityEngine.Object)[] more) =>
        Set(menu, new (string, UnityEngine.Object)[] { ("main", main.gameObject), ("controls", controls.gameObject), ("firstItem", first), ("controlsItem", help), ("backItem", back) }.Concat(more).ToArray());

    static void Set(Component on, params (string name, UnityEngine.Object value)[] fields)
    {
        var data = new SerializedObject(on);
        foreach (var (name, value) in fields)
        {
            var field = data.FindProperty(name) ?? throw new Exception($"MENU no field {name} on {on}");
            field.objectReferenceValue = value;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
