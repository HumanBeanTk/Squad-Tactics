using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Sets up the SquadTactics mutator the first time the project opens:
// imports the Ravenfield tools, builds the two prefabs and exports the mod.
// Afterwards use the menu SquadTactics > Export to rebuild it.
// Uses reflection because the Ravenfield tools don't exist yet on the first run.
[InitializeOnLoad]
public static class SquadTacticsSetup
{
    const string Folder = "Assets/SquadTactics/";
    const string MutatorPath = Folder + "SquadTactics.prefab";
    const string ModPath = Folder + "SquadTactics Mod.prefab";
    const string Game = @"C:\Program Files (x86)\Steam\steamapps\common\Ravenfield";

    static string Root { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }
    static string DoneFile { get { return Path.Combine(Root, "setup_done.txt"); } }

    static SquadTacticsSetup()
    {
        if (!File.Exists(DoneFile)) EditorApplication.delayCall += Run;
    }

    static void Log(string text)
    {
        Debug.Log("[SquadTactics setup] " + text);
        File.AppendAllText(Path.Combine(Root, "setup.log"), DateTime.Now.ToString("HH:mm:ss ") + text + "\n");
    }

    static Type Find(string name)
    {
        return AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
    }

    static void Run()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += Run;
            return;
        }
        try
        {
            if (Find("MutatorContentMod") == null)
            {
                if (SessionState.GetBool("st_imported", false)) { Log("Tools imported but not compiled yet"); return; }
                SessionState.SetBool("st_imported", true);
                string package = Path.GetFullPath(Path.Combine(Root, "..", "RFTools.unitypackage"));
                Log("Importing " + package + " exists=" + File.Exists(package));
                AssetDatabase.ImportPackage(package, false);
                return;
            }
            Log("Layer names: " + EditorApplication.ExecuteMenuItem("Ravenfield Tools/Setup Layer Names"));
            FindGame();
            Export();
            File.WriteAllText(DoneFile, "Delete this file to run the setup again.");
        }
        catch (Exception e) { Log("ERROR " + e); }
    }

    static void FindGame()
    {
        string exe = Directory.GetFiles(Game, "*.exe").FirstOrDefault(
            f => Path.GetFileName(f).ToLowerInvariant().StartsWith("ravenfield"));
        Log("Game: " + (exe ?? "NOT FOUND"));
        if (exe == null) return;
        PlayerPrefs.SetString("executable path", exe.Replace('\\', '/'));
        PlayerPrefs.Save();
    }

    static void Set(object target, string field, object value)
    {
        target.GetType().GetField(field).SetValue(target, value);
    }

    // A dot on the map: a small glowing ball without a collider, so nothing can hit it.
    static GameObject MakeDot(Transform parent, string name, string shader, Color color,
        PrimitiveType form = PrimitiveType.Sphere)
    {
        string path = Folder + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(Folder + shader));
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        EditorUtility.SetDirty(material);
        GameObject dot = GameObject.CreatePrimitive(form);
        dot.name = name;
        UnityEngine.Object.DestroyImmediate(dot.GetComponent<Collider>());
        var renderer = dot.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        dot.transform.SetParent(parent, false);
        dot.SetActive(false);
        return dot;
    }

    // Title, then label and description of each entry. Must match WHEEL in SquadTactics.txt.
    static readonly string[][] Pages =
    {
        new[] { "SQUAD",
            "MAP", "See the battle from above, send them anywhere",
            "FORMATION", "How they follow you",
            "TEAMS", "Split into Alpha and Bravo",
            "REGROUP", "Everyone back to you",
        },
        new[] { "SQUAD",
            "MAP", "See the battle from above, send them anywhere",
            "FORMATION", "How they follow you",
            "TEAMS", "Split into Alpha and Bravo",
            "REGROUP", "Everyone back to you",
            "ATTACK PLAN", "They're in a fight: tell them how",
        },
        new[] { "SQUAD",
            "MAP", "See the battle from above, send them anywhere",
            "FORMATION", "How they follow you",
            "TEAMS", "Split into Alpha and Bravo",
            "REGROUP", "Everyone back to you",
            "GO LOUD", "Open fire",
        },
        new[] { "SQUAD",
            "MAP", "See the battle from above, send them anywhere",
            "FORMATION", "How they follow you",
            "TEAMS", "Split into Alpha and Bravo",
            "REGROUP", "Everyone back to you",
            "STAY QUIET", "Hold fire until spotted",
        },
        new[] { "SQUAD",
            "MAP", "See the battle from above, send them anywhere",
            "FORMATION", "How they follow you",
            "TEAMS", "Split into Alpha and Bravo",
            "REGROUP", "Everyone back to you",
            "ATTACK PLAN", "They're in a fight: tell them how",
            "STAY QUIET", "Hold fire until spotted",
        },
        new[] { "ATTACK PLAN",
            "AUTOMATIC", "They pick what suits the ground",
            "FLANK RIGHT", "Go round the right",
            "SMOKE ASSAULT", "Smoke, wait, then rush",
            "SECURE", "Stop and dig in where they are",
            "SUPPORT BY FIRE", "Machine guns set up and cover",
            "FLANK LEFT", "Go round the left",
            "PINCER", "Hit them from both sides at once",
        },
        new[] { "FORMATION",
            "AUTOMATIC", "They adapt to the surroundings",
            "WEDGE", "Arrowhead",
            "LINE", "Side by side",
            "ECHELON RIGHT", "Diagonal to the right",
            "DIAMOND", "All-round cover",
            "STAGGERED COLUMN", "Two offset files",
            "FILE", "One behind the other",
            "ECHELON LEFT", "Diagonal to the left",
            "VEE", "Open arrowhead",
        },
        new[] { "SPACING",
            "AUTOMATIC", "Wide in the open, tight indoors",
            "TIGHT", "Shoulder to shoulder",
            "NORMAL", "A few metres apart",
            "SPREAD OUT", "Harder to hit as a group",
        },
        new[] { "TEAMS",
            "SPLIT IN TWO", "Balanced Alpha and Bravo teams",
            "ALPHA", "Next orders go to Alpha",
            "BRAVO", "Next orders go to Bravo",
            "EVERYONE", "Next orders go to both",
            "MERGE", "Back to one squad",
        },
        new[] { "APPROACH",
            "AUTOMATIC", "They pick what suits the ground",
            "FLANK RIGHT", "Go round the right",
            "SMOKE ASSAULT", "Smoke, wait, then rush",
            "SECURE", "Go there and dig in",
            "SUPPORT BY FIRE", "Machine guns set up and cover",
            "FLANK LEFT", "Go round the left",
            "PINCER", "Hit them from both sides at once",
        },
    };

    static Sprite LoadSprite(string file)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + file);
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(Folder + file);
    }

    static GameObject MakeRect(string name, Transform parent, float x, float y, float width, float height)
    {
        var made = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)made.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
        return made;
    }

    static Text MakeText(string text, Transform parent, float x, float y, float width, float height, int size, Color color)
    {
        var label = MakeRect("Text", parent, x, y, width, height).AddComponent<Text>();
        label.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/RFTools/Fonts/RobotoMono-Regular.ttf");
        label.text = text;
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    static GameObject MakeWedge(string name, Transform parent, Sprite ring, int index, int count, float size, Color color)
    {
        const float gap = 1.6f;                          // degrees between wedges
        float step = 360f / count;
        GameObject wedge = MakeRect(name, parent, 0, 0, size, size);
        var image = wedge.AddComponent<Image>();
        image.sprite = ring;
        image.color = color;
        image.raycastTarget = false;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Radial360;
        image.fillOrigin = (int)Image.Origin360.Top;
        image.fillClockwise = true;
        image.fillAmount = (step - gap) / 360f;
        wedge.transform.localEulerAngles = new Vector3(0, 0, -(index * step - step / 2 + gap / 2));
        return wedge;
    }

    // One wheel per page. The script only switches pages and highlights on and off.
    static void MakeWheel(Transform parent, Dictionary<string, UnityEngine.Object> targets)
    {
        Sprite ring = LoadSprite("ring.png"), disc = LoadSprite("disc.png");
        var dark = new Color(0.05f, 0.07f, 0.09f, 0.78f);
        var blue = new Color(0.12f, 0.45f, 1f, 0.9f);
        var soft = new Color(0.72f, 0.8f, 0.88f, 1f);

        var canvasObject = new GameObject("Wheel", typeof(RectTransform));
        canvasObject.transform.SetParent(parent, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1;

        for (int p = 0; p < Pages.Length; p++)
        {
            string[] page = Pages[p];
            int count = (page.Length - 1) / 2;
            GameObject root = MakeRect("Page" + (p + 1), canvasObject.transform, 0, 0, 660, 660);
            targets[root.name] = root;

            for (int i = 0; i < count; i++) MakeWedge("Wedge", root.transform, ring, i, count, 660, dark);
            var middle = MakeRect("Middle", root.transform, 0, 0, 280, 280).AddComponent<Image>();
            middle.sprite = disc;
            middle.color = dark;
            middle.raycastTarget = false;
            MakeText(page[0], root.transform, 0, 45, 260, 40, 26, Color.white);

            for (int i = 0; i < count; i++)
            {
                GameObject lit = MakeRect("P" + (p + 1) + "S" + (i + 1), root.transform, 0, 0, 660, 660);
                MakeWedge("Lit", lit.transform, ring, i, count, 690, blue);
                MakeText(page[2 + i * 2], lit.transform, 0, -20, 220, 90, 17, soft);
                targets[lit.name] = lit;
                lit.SetActive(false);
            }
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2 * Mathf.PI / count;
                float x = Mathf.Sin(angle) * 240, y = Mathf.Cos(angle) * 240;
                MakeText((i + 1).ToString(), root.transform, x, y + 32, 60, 24, 15, soft);
                MakeText(page[1 + i * 2], root.transform, x, y - 6, 140, 60, 19, Color.white);
            }
            root.SetActive(false);
        }

        // Text shown over the map view.
        GameObject map = MakeRect("MapUI", canvasObject.transform, 0, 0, 1920, 1080);
        var bar = MakeRect("Bar", map.transform, -785, 90, 330, 620).AddComponent<Image>();
        bar.color = dark;
        bar.raycastTarget = false;
        MakeText("MAP", map.transform, -785, 350, 300, 40, 26, Color.white);
        MakeText("<color=#4d94ff>BLUE TEAM</color>\n<color=#ff5a4d>RED TEAM</color>\n"
            + "<color=#4dff6a>YOUR SQUAD / ALPHA</color>\n<color=#ffcc1a>BRAVO</color>\nYOU",
            map.transform, -785, 240, 300, 150, 19, Color.white);
        targets["MapText"] = MakeText("", map.transform, -785, 85, 310, 110, 23, Color.white);
        MakeText("TAP RIGHT CLICK\nchoose how to attack\n\nHOLD RIGHT CLICK\nclose the map\n\n"
            + "W A S D  move\nWHEEL  zoom\n1  2  3  Alpha, Bravo, all",
            map.transform, -785, -95, 310, 210, 16, soft);
        targets["MapUI"] = map;
        map.SetActive(false);

        // Who gets the next order. Shown with the wheel and the map.
        GameObject team = MakeRect("TeamUI", canvasObject.transform, 0, 495, 460, 46);
        var plate = team.AddComponent<Image>();
        plate.color = dark;
        plate.raycastTarget = false;
        targets["TeamText"] = MakeText("", team.transform, 0, 0, 450, 40, 20, Color.white);
        targets["TeamUI"] = team;
        team.SetActive(false);

        // Names over your men's heads. The script moves them; TAG_COUNT there must match.
        for (int i = 1; i <= 12; i++)
        {
            GameObject tagged = MakeRect("Tag" + i, canvasObject.transform, 0, 0, 160, 50);
            Text who = MakeText("", tagged.transform, 0, 14, 200, 40, 14, Color.white);
            var rim = who.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0, 0, 0, 0.8f);
            var trough = MakeRect("Back", tagged.transform, 0, -12, 54, 6).AddComponent<Image>();
            trough.color = new Color(0, 0, 0, 0.6f);
            trough.raycastTarget = false;
            var life = MakeRect("Health", tagged.transform, -25, -12, 50, 3).AddComponent<Image>();
            ((RectTransform)life.transform).pivot = new Vector2(0, 0.5f);
            life.color = new Color(0.85f, 0.95f, 0.85f, 0.95f);
            life.raycastTarget = false;
            targets["Tag" + i] = tagged;
            targets["Tag" + i + "Text"] = who;
            targets["Tag" + i + "Bar"] = life;
            tagged.SetActive(false);
            tagged.transform.SetAsFirstSibling();           // under the wheel and the map
        }

        // In the bottom left corner whatever the screen's shape; long lines never wrap.
        GameObject status = MakeRect("StatusUI", canvasObject.transform, 16, 130, 600, 160);
        var corner = (RectTransform)status.transform;
        corner.anchorMin = corner.anchorMax = corner.pivot = Vector2.zero;
        corner.anchoredPosition = new Vector2(16, 130);
        Text says = MakeText("", status.transform, 0, 0, 600, 160, 16, Color.white);
        says.alignment = TextAnchor.LowerLeft;
        says.horizontalOverflow = HorizontalWrapMode.Overflow;
        says.verticalOverflow = VerticalWrapMode.Overflow;
        says.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
        targets["StatusUI"] = status;
        targets["StatusText"] = says;
        status.SetActive(false);
        status.transform.SetAsFirstSibling();
    }

    static Camera MakeMapCamera(Transform parent)
    {
        var made = new GameObject("MapCamera");
        made.transform.SetParent(parent, false);
        var camera = made.AddComponent<Camera>();
        camera.fieldOfView = 50;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 5000;
        camera.depth = 10;
        camera.enabled = false;
        return camera;
    }

    static void BuildPrefabs()
    {
        var source = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "SquadTactics.txt");
        if (source == null) throw new Exception("SquadTactics.txt is missing");

        var script = new GameObject("SquadTactics");
        Component behaviour = script.AddComponent(Find("Lua.ScriptedBehaviour"));
        Set(behaviour, "source", source);
        Set(behaviour, "behaviour", "SquadTactics");
        var named = new Dictionary<string, UnityEngine.Object>();
        named["BlipBlue"] = MakeDot(script.transform, "BlipBlue", "Blip.shader", new Color(0.15f, 0.45f, 1f));
        named["BlipRed"] = MakeDot(script.transform, "BlipRed", "Blip.shader", new Color(1f, 0.2f, 0.15f));
        named["BlipGreen"] = MakeDot(script.transform, "BlipGreen", "Blip.shader", new Color(0.2f, 1f, 0.3f));
        named["BlipGold"] = MakeDot(script.transform, "BlipGold", "Blip.shader", new Color(1f, 0.8f, 0.1f));
        named["BlipWhite"] = MakeDot(script.transform, "BlipWhite", "Blip.shader", Color.white);
        named["MapCamera"] = MakeMapCamera(script.transform);
        MakeWheel(script.transform, named);
        Array targets = Array.CreateInstance(Find("Lua.NamedTarget"), named.Count);
        int next = 0;
        foreach (var pair in named)
        {
            object target = Activator.CreateInstance(Find("Lua.NamedTarget"));
            Set(target, "name", pair.Key);
            Set(target, "value", pair.Value);
            targets.SetValue(target, next++);
        }
        Set(behaviour, "targets", targets);
        GameObject mutator = PrefabUtility.SaveAsPrefabAsset(script, MutatorPath);
        UnityEngine.Object.DestroyImmediate(script);

        object entry = Activator.CreateInstance(Find("MutatorEntry"));
        Set(entry, "name", "Squad Tactics");
        Set(entry, "description", "Your men stay in formation, break off to fight as a squad when there's contact, and "
            + "come back when it's clear. Press H for the map, formations, teams and attack plans.");
        Set(entry, "configuration", Options());
        Set(entry, "mutatorPrefab", mutator);
        Set(entry, "menuImage", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "menu.png"));

        var mod = new GameObject("SquadTactics Mod");
        Component content = mod.AddComponent(Find("MutatorContentMod"));
        FieldInfo field = content.GetType().GetField("mutators");
        var list = (IList)Activator.CreateInstance(field.FieldType);
        list.Add(entry);
        field.SetValue(content, list);
        PrefabUtility.SaveAsPrefabAsset(mod, ModPath);
        UnityEngine.Object.DestroyImmediate(mod);
        AssetDatabase.SaveAssets();
        Log("Prefabs built");
    }

    // The options page in the game. ReadOptions in SquadTactics.txt reads them by id.
    static object Options()
    {
        order = 0;
        bools = Fields("Bool");
        ranges = Fields("Range");
        dropdowns = Fields("Dropdown");

        Toggle("names", "HUD: names over your squad", true);
        Toggle("status", "HUD: squad status box", true);
        Toggle("messages", "HUD: messages", true);
        Choice("menuKey", "KEY: order wheel", "H", "J", "K", "L", "N", "O", "P", "Y");
        Choice("reviveKey", "KEY: revive and drag (hold)", "C", "B", "G", "T", "V", "X", "Z");

        Slider("mates", "SQUAD: teammates you spawn with", 5, 0, 11);
        Toggle("breakOff", "SQUAD: break off to fight on their own", true);
        Slider("breakRange", "SQUAD: how close enemies must be (m)", 90, 30, 150);
        Slider("arrive", "SQUAD: how far out they start an attack (m)", 90, 40, 120);
        Slider("pinning", "SQUAD: how hard your fire pins enemies %", 100, 0, 200);
        Toggle("revives", "SQUAD: go down instead of dying", true);
        Toggle("reviveYou", "SQUAD: they revive you too", true);
        Slider("bleedOut", "SQUAD: seconds to save him", 45, 15, 120);
        Toggle("regen", "SQUAD: heal over time", true);
        Slider("health", "SQUAD: health %", 130, 100, 300);
        Slider("smokes", "SQUAD: extra smokes per man", 2, 0, 5);
        Choice("frags", "SQUAD: grenades before they storm in", "Your men", "Everyone, enemies too", "Never");
        Choice("flankSmoke", "SQUAD: smoke to cover a flank", "Every flank", "Only with enemies around", "Never");
        Toggle("quiet", "SQUAD: start Spec Ops quietly", true);

        Choice("who", "AI: who fights as squads", "Everyone, enemies too", "My whole team", "Only my squad");
        Slider("flank", "AI: other squads' chance to flank %", 35, 0, 100);
        Slider("smokeAttack", "AI: other squads' chance to use smoke %", 40, 0, 100);
        Toggle("debug", "DEBUG: write a detailed log for bug reports", false);

        object page = Activator.CreateInstance(Find(OptionTypes + "MutatorConfiguration"));
        foreach (FieldInfo field in page.GetType().GetFields())     // the game expects no gaps
            field.SetValue(page, Array.CreateInstance(field.FieldType.GetElementType(), 0));
        Set(page, "bools", ToArray(bools));
        Set(page, "ranges", ToArray(ranges));
        Set(page, "dropdowns", ToArray(dropdowns));
        return page;
    }

    const string OptionTypes = "Ravenfield.Mutator.Configuration.";
    static int order;
    static IList bools, ranges, dropdowns;

    static IList Fields(string kind)
    {
        Type type = Find(OptionTypes + kind + "ConfigurationField");
        return (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(type));
    }

    static Array ToArray(IList list)
    {
        Array array = Array.CreateInstance(list.GetType().GetGenericArguments()[0], list.Count);
        list.CopyTo(array, 0);
        return array;
    }

    static void AddOption(IList list, string id, string text, object value)
    {
        object option = Activator.CreateInstance(list.GetType().GetGenericArguments()[0]);
        Set(option, "id", id);
        Set(option, "displayName", text);
        Set(option, "orderPriority", order++);
        Set(option, "value", value);
        list.Add(option);
    }

    static void Toggle(string id, string text, bool on)
    {
        AddOption(bools, id, text, on);
    }

    static void Slider(string id, string text, float value, float min, float max)
    {
        object data = Activator.CreateInstance(Find(OptionTypes + "RangeConfigurationField+FieldData"));
        Set(data, "value", value);
        Set(data, "min", min);
        Set(data, "max", max);
        Set(data, "wholeNumbers", true);
        AddOption(ranges, id, text, data);
    }

    static void Choice(string id, string text, params string[] labels)
    {
        object data = Activator.CreateInstance(Find(OptionTypes + "DropdownConfigurationField+FieldData"));
        Set(data, "index", id == "who" ? 2 : 0);     // only your own squad, unless you change it
        Set(data, "labels", labels);
        AddOption(dropdowns, id, text, data);
    }

    [MenuItem("SquadTactics/Export")]
    static void Export()
    {
        AssetDatabase.Refresh();
        BuildPrefabs();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModPath);
        MethodInfo method = Find("ContentExporter").GetMethod("ExportContentModObject");
        object smallest = Enum.Parse(Find("BuildMode"), "Smallest");
        var args = new object[] { prefab, smallest, null };
        bool ok = (bool)method.Invoke(null, args);
        Log("Export " + (ok ? "OK: " : "FAILED ") + args[2]);
    }

    [MenuItem("SquadTactics/Export and Play")]
    static void Play()
    {
        Export();
        Find("Paths").GetMethod("LaunchGame").Invoke(null, new object[] { "-nointro -verbose" });
    }

    // Builds the mod and gets the Steam uploader ready: newest item, new file, picture and text.
    // It doesn't publish anything. Check the window, then click Publish! yourself.
    [MenuItem("SquadTactics/Prepare Steam Upload")]
    static void PrepareUpload()
    {
        string item = Directory.Exists("Workshop Staging")
            ? Directory.GetDirectories("Workshop Staging").OrderBy(d => d).LastOrDefault() : null;
        if (item == null)
        {
            EditorUtility.DisplayDialog("No Workshop item yet", "Open Ravenfield Tools > Publish to Steam "
                + "Workshop, connect, click Create new item once, then try this again.", "Ok");
            return;
        }
        Export();
        File.Copy("Assets/Export/squadtactics mod.rfc", item + "/squadtactics mod.rfc", true);
        File.Copy(Folder + "menu.png", item + "/icon.png", true);

        var window = EditorWindow.GetWindow(Find("WorkshopWindow"));
        window.titleContent.text = "Steam Workshop";
        window.Show();
        // Unity reopens it where it was last, even if that was on a screen that's gone now.
        Rect main = EditorGUIUtility.GetMainWindowPosition();
        window.position = new Rect(main.center.x - 260, main.y + 60, 520, Mathf.Min(760, main.height - 80));
        window.Focus();
        ulong id = ulong.Parse(Path.GetFileName(item));
        if (!(bool)Call(window, "ConnectToSteam"))
        {
            Log("Upload: could not connect to Steam");
            return;
        }
        int index = Array.IndexOf((ulong[])Member(window, "localItems").GetValue(window), id);
        Member(window, "localItemIndex").SetValue(window, index);
        Call(window, "LoadSelectedItem");

        object steam = Member(window, "steamworks").GetValue(window);
        object current = Member(steam, "currentItem").GetValue(steam);
        Member(current, "title").SetValue(current, "Squad Tactics");
        Member(current, "description").SetValue(current, UploadText);
        Member(current, "previewImagePath").SetValue(current, Path.GetFullPath(item + "/icon.png"));
        Member(window, "changelog").SetValue(window, "v0.1 (the old numbers were way too high, so I'm starting over)\n"
            + "- Flanks fit the ground now: wider in the open, close in tight places, from cover to cover.\n"
            + "- New orders on the map come first. They drop what they're doing and go.\n"
            + "- Only your own squad uses the tactics by default. You can change that in the settings.\n"
            + "- If someone goes down in water, he's dead. No revive.\n"
            + "- Squads you send somewhere run there in formation.\n"
            + "- Infantry only now. Driving and boarding are gone, and so is the helper plugin.");
        window.Repaint();
        object content = Member(window, "stagedContent").GetValue(window);
        bool empty = (bool)Call(content, "IsEmpty");
        Log("Upload " + (empty ? "NOT READY, no file: " : "ready: ") + id);
    }

    const string UploadText =
        "The squad stuff in Ravenfield is really bare bones, so I made this for myself. It started as a personal mod, and now you can have it too. This is an early version (0.1), so expect bugs and rough edges.\n"
        + "\n"
        + "Your squad fights as a squad. You tell them where to go, and they sort out the cover, the smoke and the flank.\n"
        + "\n"
        + "[h2]AI disclosure[/h2]\n"
        + "This mod was made with AI the entire time. Claude (by Anthropic) wrote the code and helped write this page. The ideas and the playtesting are mine. If that's not your thing, no hard feelings.\n"
        + "\n"
        + "[h2]What they do[/h2]\n"
        + "[list]\n"
        + "[*]Move in formation with you.\n"
        + "[*]Take cover when a fight starts, then flank, pincer or push in behind smoke.\n"
        + "[*]Go wider in the open and stay close in tight places, moving from cover to cover.\n"
        + "[*]Pin enemies with their fire. Yours does it too.\n"
        + "[*]Fall back in turns when they're losing.\n"
        + "[*]Go down instead of dying, so you can revive each other. If someone goes down in water, he's gone.\n"
        + "[*]Walk around water instead of swimming, if there's a way.\n"
        + "[*]Hold fire in Spec Ops until you're spotted.\n"
        + "[/list]\n"
        + "If you give a new order on the map, they drop what they're doing and go.\n"
        + "\n"
        + "It's infantry only. They won't drive or board vehicles for you, but they do go after enemy armour.\n"
        + "\n"
        + "[h2]Controls[/h2]\n"
        + "[list]\n"
        + "[*][b]H[/b]: order wheel (map, formations, teams, regroup, attacks)\n"
        + "[*][b]Right click on the map[/b]: send them to a flag or a spot. Hold it to close the map.\n"
        + "[*][b]1, 2, 3 on the map[/b]: Alpha, Bravo or everyone, once you've split the squad\n"
        + "[*][b]Hold C[/b]: revive someone, and walk to drag him. If you're down, it gives up.\n"
        + "[/list]\n"
        + "You can change H and C.\n"
        + "\n"
        + "[h2]Settings[/h2]\n"
        + "Click the wrench next to Squad Tactics on the mutators page. You can change squad size, health, smokes, revives, the HUD and more.\n"
        + "\n"
        + "Only your own squad uses the tactics by default. If you want a harder fight, set AI to \"Everyone, enemies too\". That's heavier on your PC.\n"
        + "\n"
        + "[h2]Other mods[/h2]\n"
        + "You don't need any other mods. Mutators that give orders to AI squads or change how soldiers die can clash with this one. If you use another revive mod, turn off \"go down instead of dying\" in one of them.\n"
        + "\n"
        + "[h2]Bugs[/h2]\n"
        + "Turn on DEBUG in the settings, play until it happens again, quit, and send me Player.log from\n"
        + "%USERPROFILE%\\AppData\\LocalLow\\SteelRaven7\\RavenfieldSteam\n"
        + "Tell me the map, the game mode and which other mutators you had on.";

    static FieldInfo Member(object target, string name)
    {
        return target.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    }

    static object Call(object target, string name)
    {
        return target.GetType().GetMethod(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, null);
    }
}
