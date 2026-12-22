using UnityEngine;
using static SpellBrawl.LocalUi;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    internal readonly struct TouchDialogLayout
    {
        public readonly Rect Panel, Title, Close, Body, Field, Action;
        public readonly float Gap;

        public TouchDialogLayout(float width,float height,float touchSize,bool input)
        {
            float side = Max(92,touchSize);
            Gap = Max(18,side/6);
            float w = Clamp(width*.6f,780,920);
            float h = input ? 3*side+4*Gap+60 : 2*side+3*Gap+140;
            //  Leave a clear row above the modal for notices and the language button.
            Panel = new Rect((width-w)/2,(height-h+12+side)/2,w,h);
            Close = new Rect(Panel.xMax-Gap-side,Panel.y+Gap,side,side);
            Title = new Rect(Panel.x+Gap,Close.y,w-3*Gap-side,side);
            Action = new Rect(Title.x,Panel.yMax-Gap-side,w-2*Gap,side);
            Body = new Rect(Title.x,Close.yMax+Gap,Action.width,input ? 60 : 140);
            Field = new Rect(Title.x,input ? Body.yMax : Body.y,Action.width,side);
        }
    }

    public sealed partial class LocalGame
    {
        bool focusField;
    }
}
