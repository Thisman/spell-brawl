using UnityEngine;
using static SpellBrawl.LocalUi;

namespace SpellBrawl
{
    public sealed partial class LocalGame
    {
        Texture2D stickTrack;

        static Texture2D CreateStickTrack()
        {
            // Bake the ring once. The middle stays translucent so the player
            // can still see an approaching projectile under the control.
            const int size = 64;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false)
                { filterMode=FilterMode.Point, wrapMode=TextureWrapMode.Clamp };
            Color32 rim=Hex("#b9a2df"), light=Hex("#dfcaff"), edge=Ink, baseColor=Hex("#372658af");
            Color32 inner=Hex("#291c45ca"), tick=Hex("#dbcaffb0");
            var pixels = new Color32[size*size];
            for (int y=0;y<size;y++)
            for (int x=0;x<size;x++)
            {
                float dx=x-31.5f, dy=y-31.5f, d=dx*dx+dy*dy;
                if (d>=32*32) continue;
                pixels[y*size+x]=d>=31*31 ? edge : d>=29.75f*29.75f ? (dy>15 ? light : rim) :
                    d>=28*28 ? inner : d>=23*23 && Mathf.Min(Mathf.Abs(dx),Mathf.Abs(dy))<1 ? tick : baseColor;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            return texture;
        }

        void ShowTouchControls(TouchLayout layout)
        {
            float u = layout.Unit;
            Vector2 origin = layout.Stick;
            if (!stickTrack) stickTrack=CreateStickTrack();
            GUI.DrawTexture(TouchLayout.Square(origin,2.36f*u),stickTrack);
            var nub = origin+touch.Stick*(.73f*u);
            Disc(nub,.48f*u,Ink);
            Disc(nub,.43f*u,touch.Stick.sqrMagnitude>.02f ? Gold : Pale);
            Disc(nub,.38f*u,Hex("#7854b3"));

            // A reticle distinguishes the camera stick from movement.
            void Tick(Vector2 direction)
            {
                Vector2 c = nub+direction*(.19f*u);
                Vector2 size = Vector2.one*(.055f*u)+new Vector2(Mathf.Abs(direction.x),Mathf.Abs(direction.y))*(.09f*u);
                ui.Fill(new Rect(c-size*.5f,size),Cream);
            }
            Tick(Vector2.right); Tick(Vector2.left); Tick(Vector2.up); Tick(Vector2.down);
            ui.Fill(TouchLayout.Square(nub,.08f*u),Cream);

            // The GUI y axis points down, while positive input moves forward.
            TouchKey(layout.Arrow(Vector2.down),-90,touch.Move.y>0);
            TouchKey(layout.Arrow(Vector2.up),90,touch.Move.y<0);
            TouchKey(layout.Arrow(Vector2.left),180,touch.Move.x<0);
            TouchKey(layout.Arrow(Vector2.right),0,touch.Move.x>0);
            TouchKey(layout.JumpButton,-90,touch.Jump,true);
        }

        // Stepped silhouette at the same pixel scale as the equipment frames.
        void Disc(Vector2 c,float radius,Color color)
        {
            float step = radius*.2f;
            void Strip(float half,float y,float h) =>
                ui.Fill(new Rect(c.x-half*step,c.y+y*step,2*half*step,h*step),color);
            Strip(5,-2,4);
            for (int i=0;i<3;i++)
            {
                Strip(4-i,-3-i,1);
                Strip(4-i,2+i,1);
            }
        }

        void TouchKey(Rect box,float angle,bool active,bool jump=false)
        {
            float size = box.width;
            if (active) box.y += 3;
            ui.Bevel(Shift(box,0,active ? 1 : 5),8,Ink);
            ui.Bevel(box,8,active || jump ? Gold : Hex("#bba0e1"));
            ui.Bevel(TouchLayout.Square(box.center,size-7),6,
                Hex(active ? "#f5ab37" : jump ? "#784280" : "#392b5a"));
            ui.Fill(new Rect(box.x+10,box.y+4,size-20,4),Hex("#ffffff38"));
            ui.Fill(new Rect(box.x+10,box.yMax-9,size-20,5),Hex("#140b2e50"));
            var saved = GUI.matrix;
            // Rotate in logical space before applying the screen's UI scale.
            GUI.matrix = saved * Matrix4x4.TRS(box.center,Quaternion.Euler(0,0,angle),Vector3.one)
                * Matrix4x4.Translate(-box.center);
            var icon = TouchLayout.Square(box.center,size*.58f);
            var tint = active ? Ink : jump ? Gold : Cream;
            if (jump)
            {
                ui.Stamp(Shift(icon,-size*.12f,0),Icon.ChevronRight,tint);
                ui.Stamp(Shift(icon,size*.12f,0),Icon.ChevronRight,tint);
            }
            else ui.Stamp(icon,Icon.ArrowRight,tint);
            GUI.matrix = saved;
        }
    }
}
