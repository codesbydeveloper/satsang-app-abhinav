using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace SatsangSpark.Editor
{
    /// <summary>
    /// The screens the app is checked on (30 Dec 2026), in dp, for the Game view: menu Satsang Spark → Dev → Screen Size.
    /// An item adds its size to the Game view's list (once) and selects it, also in Play mode: changing from the Fold's
    /// cover to its open screen while the app runs is the folding test. The app's scale follows the real Game view size
    /// (UiScale.EditorShortDp). Unity has no public API for the list, so it is reached by reflection; if a Unity version
    /// changes it, a warning says to add the size by hand.
    /// </summary>
    public static class ScreenSizes
    {
        public readonly struct Size
        {
            public readonly string Name;
            public readonly int Width, Height;
            public Size(string name, int width, int height) { Name = name; Width = width; Height = height; }
            public string Label => $"Satsang {Name}";
        }

        public static readonly Size SmallPhone = new Size("Small phone", 360, 640), Phone = new Size("Phone", 412, 915),
            ZFlip = new Size("Galaxy Z Flip", 412, 1004), FoldCover = new Size("Galaxy Fold cover", 344, 882),
            FoldOpen = new Size("Galaxy Fold open", 673, 841), FoldOpenTurned = new Size("Galaxy Fold open, turned", 841, 673),
            Tablet = new Size("iPad", 768, 1024), AndroidTablet = new Size("Android tablet", 800, 1280),
            IPad11 = new Size("iPad 11 inch", 834, 1194), IPad13 = new Size("iPad 12.9 inch", 1024, 1366);

        public static readonly IReadOnlyList<Size> All = new[]
        {
            SmallPhone, Phone, ZFlip, FoldCover, FoldOpen, FoldOpenTurned, Tablet, AndroidTablet, IPad11, IPad13,
        };

        const string Menu = "Satsang Spark/Dev/Screen Size/";

        [MenuItem(Menu + "Small phone 360 x 640", false, 1)] static void UseSmallPhone() => Use(SmallPhone);
        [MenuItem(Menu + "Phone 412 x 915", false, 2)] static void UsePhone() => Use(Phone);
        [MenuItem(Menu + "Galaxy Z Flip 412 x 1004", false, 3)] static void UseZFlip() => Use(ZFlip);
        [MenuItem(Menu + "Galaxy Fold cover 344 x 882", false, 20)] static void UseFoldCover() => Use(FoldCover);
        [MenuItem(Menu + "Galaxy Fold open 673 x 841", false, 21)] static void UseFoldOpen() => Use(FoldOpen);
        [MenuItem(Menu + "Galaxy Fold open, turned 841 x 673", false, 22)] static void UseFoldOpenTurned() => Use(FoldOpenTurned);
        [MenuItem(Menu + "iPad 768 x 1024", false, 40)] static void UseTablet() => Use(Tablet);
        [MenuItem(Menu + "Android tablet 800 x 1280", false, 41)] static void UseAndroidTablet() => Use(AndroidTablet);
        [MenuItem(Menu + "iPad 11 inch 834 x 1194", false, 42)] static void UseIPad11() => Use(IPad11);
        [MenuItem(Menu + "iPad 12.9 inch 1024 x 1366", false, 43)] static void UseIPad13() => Use(IPad13);

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static void Use(Size size)
        {
            try
            {
                int index = IndexOf(size);
                var type = EditorType("GameView");
                var view = EditorWindow.GetWindow(type);
                Required(type.GetProperty("selectedSizeIndex", Any), "GameView.selectedSizeIndex").SetValue(view, index);
                view.Repaint();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Satsang Spark: could not set the Game view to {size.Width} x {size.Height} ({e.Message}). " +
                                 "Add it by hand: Game view → size list → + → Fixed Resolution.");
            }
        }

        /// <summary>The size's place in the Game view's list for the current platform; added when it is not there yet.</summary>
        static int IndexOf(Size size)
        {
            var sizesType = EditorType("GameViewSizes");
            var sizes = Required(typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance"), "GameViewSizes.instance").GetValue(null);
            var group = Required(sizesType.GetProperty("currentGroup", Any), "GameViewSizes.currentGroup").GetValue(sizes);
            var groupType = group.GetType();
            var sizeType = EditorType("GameViewSize");
            var get = Required(groupType.GetMethod("GetGameViewSize", Any), "GetGameViewSize");
            var total = Required(groupType.GetMethod("GetTotalCount", Any), "GetTotalCount");
            var text = Required(sizeType.GetProperty("baseText", Any), "baseText");
            int count = (int)total.Invoke(group, null);
            for (int i = 0; i < count; i++)
                if ((string)text.GetValue(get.Invoke(group, new object[] { i })) == size.Label) return i;

            var kind = EditorType("GameViewSizeType");
            var constructor = Required(sizeType.GetConstructor(new[] { kind, typeof(int), typeof(int), typeof(string) }), "GameViewSize()");
            var added = constructor.Invoke(new[] { Enum.Parse(kind, "FixedResolution"), size.Width, size.Height, size.Label });
            Required(groupType.GetMethod("AddCustomSize", Any), "AddCustomSize").Invoke(group, new[] { added });
            sizesType.GetMethod("SaveToHDD", Any)?.Invoke(sizes, null);
            return count;
        }

        static Type EditorType(string name) => Required(typeof(EditorWindow).Assembly.GetType("UnityEditor." + name), name);

        static T Required<T>(T member, string name) where T : class => member ?? throw new MissingMemberException(name + " not found");
    }
}
