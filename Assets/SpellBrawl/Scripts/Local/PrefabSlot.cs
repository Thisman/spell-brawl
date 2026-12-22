using UnityEngine;
using UnityEngine.UIElements;

namespace SpellBrawl
{
    // Keep a single editable UIDocument on the prefab. Embed its tree in the
    // parent's panel so buttons share the same focus and input dispatcher.
    [UxmlElement]
    public partial class PrefabSlot : VisualElement
    {
        GameObject prefab;

        [UxmlAttribute]
        public GameObject Prefab
        {
            get => prefab;
            set
            {
                if (prefab == value) return;
                prefab = value;
                Clear();
                if (prefab && prefab.TryGetComponent<UIDocument>(out var document) && document.visualTreeAsset)
                    document.visualTreeAsset.CloneTree(this);
            }
        }
    }
}
