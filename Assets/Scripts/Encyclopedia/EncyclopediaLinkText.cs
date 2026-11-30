using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

// a text with links in it (the glossary words and bold words that name a page, <link="kw:word">, and the Max Level Bonus
// label): while the pointer is over the text it finds the link under it every frame and tells the Encyclopedia when that
// changes (minus one: no link), and a left click on a link tells it which (Tommy, 2026-11-30: a word opens its page). a
// click the Encyclopedia doesn't use (off the links, or on a word with no page) goes on to whatever holds the text, so a
// box that opens something still does
[RequireComponent(typeof(TMP_Text))]
public class EncyclopediaLinkText : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public Action<EncyclopediaLinkText, int> onLink;
    // true when the click opened something
    public Func<EncyclopediaLinkText, int, bool> onClick;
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

    public void OnPointerClick(PointerEventData eventData)
    {
        int link = eventData.button == PointerEventData.InputButton.Left
            ? TMP_TextUtilities.FindIntersectingLink(Text, eventData.position, eventCamera) : -1;
        if (link >= 0 && onClick != null && onClick(this, link)) return;
        if (transform.parent != null) ExecuteEvents.ExecuteHierarchy(transform.parent.gameObject, eventData, ExecuteEvents.pointerClickHandler);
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
