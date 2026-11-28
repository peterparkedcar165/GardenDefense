using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

// a text with links in it (the glossary words, <link="kw:word">, and the Max Level Bonus label): while the pointer is
// over the text it finds the link under it every frame and tells the Encyclopedia when that changes (minus one: no link)
[RequireComponent(typeof(TMP_Text))]
public class EncyclopediaLinkText : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Action<EncyclopediaLinkText, int> onLink;
    public Camera eventCamera;
    private TMP_Text text;
    private bool hovered;
    private int current = -1;

    public TMP_Text Text => text != null ? text : text = GetComponent<TMP_Text>();

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        Set(-1);
    }

    private void OnDisable()
    {
        hovered = false;
        Set(-1);
    }

    private void Update()
    {
        if (!hovered || Mouse.current == null) return;
        Set(TMP_TextUtilities.FindIntersectingLink(Text, Mouse.current.position.ReadValue(), eventCamera));
    }

    private void Set(int link)
    {
        if (link == current) return;
        current = link;
        onLink?.Invoke(this, link);
    }
}
