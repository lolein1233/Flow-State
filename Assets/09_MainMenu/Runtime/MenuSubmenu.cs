using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowState.Menu
{
    // GALERÍA and CONFIG are two more spreads of the pause menu's blackbook: same stock shader, same cut-outs, same lettering.
    public sealed class MenuSubmenu : MonoBehaviour
    {
        public const float ReducedMotionScale = .6f;
        public const string MotionChosen = "FS.Menu.Motion.Chosen";
        const float LeafWidth = 590, LeafHeight = 764, Slap = .17f, Turn = .42f, Opened = .95f, CloseSpeed = 3;

        public Texture2D[] gallery;
        [Tooltip("One per photo, in capitals.")] public string[] captions;
        [Tooltip("Blackbook_StickersAtlas, the same one the pause menu uses.")] public Texture2D stickers;
        public TMP_FontAsset marker, small;
        public CanMotion motion;
        public MenuCameraFeedback cameraFeedback;

        struct Cutout { public RectTransform root; public float delay; }
        struct Print { public RectTransform root; public RawImage photo; }

        static readonly Color Ink = new Color32(27, 22, 28, 255), Blood = new Color32(149, 33, 36, 255);
        static readonly Color Paper = new Color32(236, 231, 219, 255), Tape = new Color32(209, 196, 160, 226);
        static readonly Color Chosen = new Color32(255, 205, 92, 255);
        static readonly Rect TornPaper = new Rect(.55f, .02f, .435f, .325f);

        readonly List<Cutout> galleryCuts = new List<Cutout>(), settingsCuts = new List<Cutout>();
        readonly Print[] prints = new Print[3];
        readonly RawImage[] rows = new RawImage[3];
        readonly TMP_Text[] values = new TMP_Text[2];
        readonly TMP_Text[] titles = new TMP_Text[2];
        Material stock;
        Canvas canvas;
        RawImage veil, lid;
        RectTransform book, leftLeaf, galleryPage, settingsPage, caption;
        TMP_Text captionText, counter;
        MenuAction mode;
        int selected, photo;
        float age, pile, pileFrom, pileAge, captionAge, valueAge;
        bool open;

        public bool IsOpen => open;

        void Awake()
        {
            // Reduced motion only counts when it was picked here: older builds left it saved on their own.
            bool reduced = PlayerPrefs.GetInt(MotionChosen, 0) == 1 && PlayerPrefs.GetFloat("FS.Menu.Motion", 1) < .8f;
            motion.motionScale = cameraFeedback.motionScale = reduced ? ReducedMotionScale : 1;
            PlayerPrefs.SetFloat("FS.Menu.Motion", motion.motionScale);

            AudioListener.volume = PlayerPrefs.GetFloat("FS.Audio.Master", 1);
            BuildBook();
            BuildGallery();
            BuildSettings();
            canvas.gameObject.SetActive(false);
        }

        public void Open(MenuAction action)
        {
            mode = action;
            selected = photo = 0;
            pile = pileFrom = 0;
            pileAge = captionAge = valueAge = 99;
            age = 0;
            open = true;
            galleryPage.gameObject.SetActive(mode == MenuAction.Gallery);
            settingsPage.gameObject.SetActive(mode != MenuAction.Gallery);
            canvas.gameObject.SetActive(true);
            Refresh();
            Pose(1);
        }

        public void Navigate(int direction)
        {
            if (mode == MenuAction.Gallery)
            {
                photo += direction;
                pileFrom = pile;
                pileAge = captionAge = 0;
            }
            else selected = GraffitiPlacement.Wrap(selected + direction, rows.Length);
            Refresh();
        }

        public void Confirm()
        {
            if (mode == MenuAction.Gallery)
            {
                Navigate(1);
                return;
            }

            if (selected == 0)
            {
                AudioListener.volume = AudioListener.volume > .99f ? 0 : Mathf.Min(1, AudioListener.volume + .25f);
                PlayerPrefs.SetFloat("FS.Audio.Master", AudioListener.volume);
            }
            else if (selected == 1)
            {
                float value = motion.motionScale > .8f ? ReducedMotionScale : 1;
                motion.motionScale = cameraFeedback.motionScale = value;
                PlayerPrefs.SetFloat("FS.Menu.Motion", value);
                PlayerPrefs.SetInt(MotionChosen, 1);
            }
            else Close();

            valueAge = 0;
            Refresh();
        }

        // The menu gets its input back at once; the book finishes closing on its own.
        public void Close()
        {
            open = false;
            PlayerPrefs.Save();
        }

        void Refresh()
        {
            if (mode == MenuAction.Gallery)
            {
                if (gallery.Length == 0) return;
                int shown = GraffitiPlacement.Wrap(photo, gallery.Length);
                captionText.text = shown < captions.Length ? captions[shown] : "";
                counter.text = (shown + 1).ToString("00") + " / " + gallery.Length.ToString("00");
                return;
            }

            values[0].text = Mathf.RoundToInt(AudioListener.volume * 100) + "%";
            values[1].text = motion.motionScale > .8f ? "SÍ" : "REDUCIDO";
        }

        void Update()
        {
            if (!canvas.gameObject.activeSelf) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            age = open ? Mathf.Min(Opened, age + dt) : age - dt * CloseSpeed;
            if (age <= 0 && !open)
            {
                canvas.gameObject.SetActive(false);
                return;
            }

            pileAge += dt;
            captionAge += dt;
            valueAge += dt;
            pile = Mathf.Lerp(pileFrom, photo, Mathf.SmoothStep(0, 1, pileAge / .42f));
            Pose(1 - Mathf.Exp(-16 * dt));
        }

        void Pose(float follow)
        {
            float rise = 1 - Mathf.Pow(1 - Mathf.Clamp01(age / .34f), 3);
            float turn = Mathf.SmoothStep(0, 1, (age - .1f) / (Turn - .1f));
            veil.color = new Color(.035f, .018f, .06f, .62f * Mathf.Clamp01(age / .22f));
            // Closed, only the right half shows: it comes in centred and makes room as the cover turns.
            book.anchoredPosition = new Vector2(-LeafWidth * .5f * (1 - turn), -1000 * (1 - rise));
            book.localRotation = Quaternion.Euler(0, 0, -1.1f - 11 * (1 - rise));
            float fold = -Mathf.Cos(turn * Mathf.PI);
            leftLeaf.localScale = new Vector3(Mathf.Abs(fold) < .01f ? .01f : fold, 1, 1);
            lid.enabled = fold < 0;

            foreach (var cut in mode == MenuAction.Gallery ? galleryCuts : settingsCuts)
            {
                float landed = (age - Turn - cut.delay) / Slap;
                cut.root.localScale = Vector3.one * (landed <= 0 ? 0 : 1 + .3f * Mathf.Pow(1 - Mathf.Clamp01(landed), 2));
            }

            float hue = Time.unscaledTime * .09f;
            foreach (var title in titles)
                if (title.isActiveAndEnabled)
                    title.colorGradient = new VertexGradient(Foil(hue), Foil(hue + .3f), Foil(hue + .55f), Foil(hue + .85f));

            if (mode == MenuAction.Gallery) PosePile();
            else PoseRows(follow);
        }

        static Color Foil(float hue) => Color.HSVToRGB(Mathf.Repeat(hue, 1), .3f, 1);

        // `pile` runs through the photos: its whole part is the one on top and its fraction how far it has been taken off.
        void PosePile()
        {
            if (gallery.Length == 0) return;
            int top = Mathf.FloorToInt(pile);
            float off = pile - top;
            for (int i = 0; i < prints.Length; i++)
            {
                int index = top + i;
                float depth = Mathf.Max(0, i - off), lean = -1.4f + 1.2f * Mathf.Sin(index * 2.4f);
                prints[i].photo.texture = gallery[GraffitiPlacement.Wrap(index, gallery.Length)];
                var root = prints[i].root;
                root.anchoredPosition = new Vector2(16 * depth, -46 - 5 * depth);
                root.localRotation = Quaternion.Euler(0, 0, lean + depth * (index % 2 == 0 ? 2.3f : -2.3f));
                if (i > 0) continue;
                root.anchoredPosition += new Vector2(-1420 * off * off, 90 * Mathf.Sin(off * Mathf.PI));
                root.localRotation *= Quaternion.Euler(0, 0, 21 * off);
            }

            caption.localScale *= 1 + .16f * Mathf.Pow(1 - Mathf.Clamp01(captionAge / .2f), 2);
        }

        void PoseRows(float follow)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                bool chosen = i == selected;
                var root = rows[i].rectTransform.parent as RectTransform;
                float lean = i == 1 ? -1.3f : 1.1f;
                root.anchoredPosition = new Vector2(
                    Mathf.Lerp(root.anchoredPosition.x, LeafWidth * .5f + (chosen ? -26 : 8), follow), root.anchoredPosition.y);
                root.localRotation = Quaternion.Slerp(root.localRotation, Quaternion.Euler(0, 0, chosen ? lean + 1.6f : lean), follow);
                if (chosen) root.localScale *= 1.05f;
                rows[i].color = Color.Lerp(rows[i].color, chosen ? Chosen : Color.white, follow);
                if (i < values.Length)
                    values[i].rectTransform.localScale = Vector3.one *
                        (1 + (chosen ? .3f * Mathf.Pow(1 - Mathf.Clamp01(valueAge / .22f), 2) : 0));
            }
        }

        void BuildBook()
        {
            stock = new Material(Resources.Load<Shader>("UI/BlackbookStock"));
            canvas = new GameObject("Blackbook · submenus", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1;

            veil = Node("Veil", canvas.transform, 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
            veil.rectTransform.anchorMin = Vector2.zero;
            veil.rectTransform.anchorMax = Vector2.one;

            book = Node("Book", canvas.transform, 0, 0, 0, 0);
            // Leaves the can in sight on the right.
            book.anchorMin = book.anchorMax = new Vector2(.35f, .5f);
            var right = Leaf(book, 1);
            leftLeaf = Leaf(book, -1);
            lid = Stock(leftLeaf, 2, -LeafWidth * .5f - 14, 0, LeafWidth + 44, LeafHeight + 34, new Color32(42, 43, 48, 255));
            galleryPage = Node("Gallery", book, 0, 0, 0, 0);
            settingsPage = Node("Settings", book, 0, 0, 0, 0);
            leftLeaf.SetSiblingIndex(right.GetSiblingIndex() + 1);
        }

        RectTransform Leaf(Transform parent, int side)
        {
            var leaf = Node(side < 0 ? "Left leaf" : "Right leaf", parent, 0, 0, 0, 0);
            float middle = side * LeafWidth * .5f;
            Stock(leaf, 8, middle + 26, -26, LeafWidth * 1.2f, LeafHeight * 1.2f, new Color(0, 0, 0, .6f));
            Stock(leaf, 2, middle + side * 14, 0, LeafWidth + 44, LeafHeight + 34, new Color32(42, 43, 48, 255));
            Stock(leaf, 3, side * (LeafWidth + 9), 0, 36, LeafHeight, Paper, 0, side < 0 ? 100 : 4);
            Stock(leaf, side < 0 ? 0 : 1, middle, 0, LeafWidth, LeafHeight, Paper, 0, side < 0 ? 12 : 17);
            Stock(leaf, 11, side * 95, 0, 190, LeafHeight, Color.white, side < 0 ? 0 : 180);
            return leaf;
        }

        void BuildGallery()
        {
            Title(0, galleryPage, "GALERÍA", -LeafWidth * .5f, 302, 106, galleryCuts);
            for (int i = prints.Length - 1; i >= 0; i--)
            {
                var pileRoot = Cut(galleryCuts, "Print", galleryPage, 0, 0, 0, 0, 0, .1f - i * .05f);
                var root = Node("Card", pileRoot, 0, 0, 0, 0);
                Stock(root, 8, 10, -14, 1068, 680, new Color(0, 0, 0, .5f));
                Stock(root, 9, 0, 0, 960, 554, new Color32(247, 243, 233, 255));
                prints[i] = new Print { root = root, photo = Stock(root, 14, 0, 0, 920, 517.5f, Color.white) };
                Stock(root, 4, -456, 252, 166, 42, Tape, 38);
                Stock(root, 4, 456, 256, 166, 42, Tape, -36, 3);
            }

            caption = Cut(galleryCuts, "Caption", galleryPage, -250, -336, 640, 104, 1.8f, .24f);
            Sticker(caption, TornPaper, 0, 0, 640, 104);
            captionText = Write(caption, "", marker, 54, 24, -4, 500, 84, Ink);
            var number = Cut(galleryCuts, "Counter", galleryPage, 440, 322, 0, 0, -2, .16f);
            counter = Write(number, "", marker, 52, 0, 0, 260, 64, Blood);
            Sticker(Cut(galleryCuts, "Thumb", galleryPage, 532, -262, 0, 0, -11, .3f), new Rect(.08f, .39f, .4f, .58f), 0, 0, 190, 184);
            Hint(galleryPage, "←  →  PASAR FOTO        ESC / B  VOLVER", 300, galleryCuts);
        }

        void BuildSettings()
        {
            Title(1, settingsPage, "CONFIG", LeafWidth * .5f, 268, 128, settingsCuts);
            for (int i = 0; i < 2 && i < gallery.Length; i++)
            {
                var root = Cut(settingsCuts, "Photo", settingsPage, i == 0 ? -330 : -268, i == 0 ? 206 : -196, 0, 0, i == 0 ? 3.4f : -4.2f, .02f + i * .06f);
                Stock(root, 8, 8, -10, 520, 320, new Color(0, 0, 0, .45f));
                Stock(root, 9, 0, 0, 468, 272, new Color32(247, 243, 233, 255));
                Stock(root, 14, 0, 0, 444, 249.75f, Color.white).texture = gallery[i];
                Stock(root, 4, i == 0 ? -206 : 196, 124, 128, 36, Tape, i == 0 ? 36 : -33);
            }

            Sticker(Cut(settingsCuts, "Tag", settingsPage, -306, 6, 0, 0, -3, .14f), new Rect(0, .015f, .538f, .37f), 0, 0, 489, 167);
            Sticker(Cut(settingsCuts, "Eyes", settingsPage, -86, -308, 0, 0, 12, .3f), new Rect(.56f, .38f, .42f, .6f), 0, 0, 150, 148);

            string[] labels = { "AUDIO", "MOVIMIENTO", "VOLVER" };
            for (int i = 0; i < rows.Length; i++)
            {
                var root = Cut(settingsCuts, labels[i], settingsPage, LeafWidth * .5f, 104 - 146 * i, 0, 0, 0, .12f + i * .06f);
                rows[i] = Sticker(root, TornPaper, 0, 0, 556, 118);
                Write(root, (i + 1).ToString("00"), marker, 20, -226, -4, 40, 40, Blood);
                Write(root, labels[i], marker, 50, -38, -4, 310, 84, Ink).alignment = TextAlignmentOptions.Left;
                if (i < values.Length) (values[i] = Write(root, "", marker, 38, 142, -4, 180, 84, Blood)).alignment = TextAlignmentOptions.Right;
            }

            Hint(settingsPage, "←  →  ELEGIR      ENTER / A  CAMBIAR      ESC / B  VOLVER", LeafWidth * .5f, settingsCuts);
        }

        void Title(int index, Transform page, string word, float x, float y, float size, List<Cutout> cuts)
        {
            var root = Cut(cuts, word, page, x, y, 0, 0, -1.8f, 0);
            var title = titles[index] = Write(root, word, marker, size, 0, 0, LeafWidth, 160, Color.white);
            title.enableVertexGradient = true;
            title.outlineWidth = .13f;
            title.outlineColor = new Color32(24, 12, 34, 255);
        }

        void Hint(Transform page, string text, float x, List<Cutout> cuts) =>
            Write(Cut(cuts, "Hint", page, x, -361, 0, 0, 0, .3f), text, small, 17, 0, 0, 560, 30, new Color(Ink.r, Ink.g, Ink.b, .9f));

        static RectTransform Cut(List<Cutout> cuts, string name, Transform parent, float x, float y, float w, float h, float angle, float delay)
        {
            var root = Node(name, parent, x, y, w, h, angle);
            cuts.Add(new Cutout { root = root, delay = Mathf.Max(0, delay) });
            return root;
        }

        static RectTransform Node(string name, Transform parent, float x, float y, float w, float h, float angle = 0)
        {
            var node = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            node.SetParent(parent, false);
            node.sizeDelta = new Vector2(w, h);
            node.anchoredPosition = new Vector2(x, y);
            node.localRotation = Quaternion.Euler(0, 0, angle);
            return node;
        }

        // BlackbookStock reads which material to draw in the whole part of the UVs, and which wear in the other axis.
        RawImage Stock(Transform parent, int kind, float x, float y, float w, float h, Color color, float angle = 0, int wear = 0)
        {
            var image = Node("Stock " + kind, parent, x, y, w, h, angle).gameObject.AddComponent<RawImage>();
            image.material = stock;
            image.uvRect = new Rect(kind + .0001f, wear + .0001f, .9998f, .9998f);
            image.color = color;
            return image;
        }

        RawImage Sticker(Transform parent, Rect uv, float x, float y, float w, float h)
        {
            var image = Node("Sticker", parent, x, y, w, h).gameObject.AddComponent<RawImage>();
            image.texture = stickers;
            image.uvRect = uv;
            return image;
        }

        static TMP_Text Write(Transform parent, string text, TMP_FontAsset font, float size, float x, float y, float w, float h, Color color)
        {
            var label = Node("Text", parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = 14;
            label.enableAutoSizing = true;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        void OnDestroy()
        {
            if (stock) Destroy(stock);
        }
    }
}
