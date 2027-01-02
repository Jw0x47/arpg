using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        Texture2D vista;

        // A single painted skyline. Build it once, including its water reflection,
        // instead of submitting thousands of tiny IMGUI shapes on every frame.
        static Texture2D PaintVista()
        {
            const int width=1600,height=900,shore=566;
            Color32[] pixels=new Color32[width*height];
            var random=new System.Random(31247);
            int Roll(int n)=>random.Next(n);
            int At(int x,int y)=>(height-y-1)*width+x;
            void Span(int x,int u,int y,Color32 c)
            {
                if((uint)y>=height)return;
                x=Mathf.Max(0,x); u=Mathf.Min(width,u);
                if(x>=u)return;
                int row=At(0,y);
                for(int i=x;i<u;i++)pixels[row+i]=c;
            }
            void Rect(int x,int y,int w,int h,Color32 c)
            {
                for(int j=y;j<y+h;j++)Span(x,x+w,j,c);
            }
            void Peak(int x,int baseY,int half,int h,Color32 c)
            {
                for(int i=0;i<h;i++){
                    int r=half*(h-i)/h;
                    Span(x-r,x+r+1,baseY-i,c);
                }
            }
            Color top=Hex(0x1d415d),horizon=Hex(0xffb074),haze=Hex(0xffedd1);
            for(int y=0;y<shore;y++)
            {
                Color sky=Color.Lerp(top,Hex(0x94b5bc),Mathf.SmoothStep(0,1,y/300f));
                sky=Color.Lerp(sky,horizon,Mathf.SmoothStep(0,1,(y-175)/315f));
                int start=At(0,y);
                for(int x=0;x<width;x++)
                {
                    float r=(x-1130)*(x-1130)+(y-254)*(y-254);
                    pixels[start+x]=Color.Lerp(sky,haze,r<13456 ? 1 : .75f/(1+r/47000));
                }
            }
            // Sunlit clouds, with wind-sheared tails.
            for(int i=0;i<88;i++){
                int x=Roll(width),y=74+Roll(310),w=18+Roll(155);
                var c=Color.Lerp(pixels[At(x,y)],haze,.12f+Roll(32)*.01f);
                for(int j=0;j<5;j++)Span(x+j*w/10,x+w-j*w/8,y-j,c);
            }
            for(int k=0;k<3;k++)
            {
                Color ridge=Color.Lerp(Hex(0xcb9686),Hex(0x6a7085),k*.35f);
                for(int x=0;x<width;x++)
                {
                    int y=442+k*46-(int)(154*Mathf.PerlinNoise(.004f*x,17.4f+k*7)+36*Mathf.PerlinNoise(.019f*x,k+3.7f));
                    Rect(x,y,1,shore-y,ridge);
                }
            }
            void Spire(int x,int y,int w,int h,Color32 c,Color32 light,bool flag)
            {
                Rect(x-w,y,w*2,shore-y,c);
                Rect(x+1,y,w-1,shore-y,light);
                Rect(x-w-3,y-3,2*w+6,6,c);
                Peak(x,y-4,w+4,h,c);
                Rect(x-1,y-h-19,2,18,c);
                // Copper ridge, tiled steps and slit windows on the larger roofs.
                if(w>=23){
                    for(int j=0;j<h;j++){
                        int extent=(w+4)*(h-j)/h;
                        Span(x+extent/3,x+extent,y-4-j,Color.Lerp(c,light,.46f));
                        if(j%17==0)Span(x-extent-2,x+extent+3,y-4-j,c);
                    }
                    Rect(x-w-2,y+5,w*2+4,2,Hex(0xb17f5b));
                    for(int j=-1;j<=1;j++){
                        int u=x+j*w/2;
                        Peak(u,y-8,5,10,c);
                        Rect(u-3,y-10,6,7,c);
                        Rect(u-1,y-9,2,4,Hex(0xffd681));
                    }
                }
                if(flag)
                    for(int j=0;j<12;j++)Span(x+1,x+28-j,y-h-18+j,Hex(0xb34939));
                for(int row=y+17;row<shore-8;row+=32)
                {
                    if(Roll(4)==0) Rect(x-w-2,row-8,2*w+4,4,c);
                    for(int col=x-w+4;col<x+w-3;col+=8)
                        Rect(col,row,3,8,Roll(3)==0?Hex(0xffcf76):c);
                }
            }
            for(int i=0;i<64;i++)
            {
                int x=i*27;
                Spire(x,378+Roll(94),9+Roll(19),20+Roll(74),Hex(0x766478),Hex(0x967477),false);
            }
            // Stepped arcanist's tower against the sun.
            Color old=Hex(0x44445b),lit=Hex(0x825f60);
            Spire(1054,260,39,125,old,lit,false);
            Spire(1054,166,15,74,old,lit,true);
            Spire(1107,314,23,93,old,lit,false);
            Spire(1009,299,19,111,old,lit,false);
            Spire(968,365,35,70,old,lit,true);
            Spire(1074,392,79,74,old,lit,false);
            for(int i=0;i<6;i++)
                Spire(1145+39*i,362+Roll(65),23,56+Roll(51),old,lit,i==3);
            // Aqueduct apertures cut away to the distant skyline.
            void Bridge(int y,int pitch,int high,Color32 c)
            {
                for(int x=0;x<width;x++)
                {
                    float offset=(x%pitch-pitch*.5f)/(pitch*.38f);
                    int depth=Mathf.Abs(offset)>=1?shore-y:Mathf.RoundToInt(high*(1-Mathf.Sqrt(1-offset*offset)));
                    Rect(x,y,1,depth+13,c);
                    if(x%19<5)Rect(x,y-8,1,8,c);
                }
                Rect(0,y-9,width,3,c);
                Rect(0,y+6,width,2,Hex(0x986f54));
            }
            Bridge(426,85,58,Hex(0x393d51));
            Color wall=Hex(0x18293c),face=Hex(0x344253);
            for(int i=0;i<9;i++)Spire(481+i*53,374+Roll(118),32+Roll(26),36+Roll(65),wall,face,i%3==0);
            Spire(712,289,27,84,wall,face,false);
            Spire(1512,238,62,130,wall,face,true);
            Spire(1450,359,40,86,wall,face,true);
            Spire(1588,311,36,77,wall,face,false);
            Bridge(470,174,76,wall);
            Rect(0,shore-9,width,9,wall);
            for(int y=shore;y<height;y++){
                int offset=Roll(17)-8;
                Color water=Color.Lerp(Hex(0x4b7081),Ink,(y-shore)/290f);
                for(int x=0;x<width;x++)
                {
                    if(Roll(110)==0)offset=Roll(32)-16;
                    var reflected=pixels[At(Mathf.Clamp(x+offset,0,width-1),shore-16-(y-shore)*9/10)];
                    pixels[At(x,y)]=Color.Lerp(reflected,water,.56f);
                }
            }
            for(int i=0;i<310;i++)
            {
                int y=shore+Roll(187),x=1130+Roll(300)-150;
                Span(x,x+6+Roll(29),y,Color.Lerp(pixels[At(x,y)],Gold,Roll(67)*.01f));
            }
            for(int i=0;i<11;i++)
            {
                int x=1220+Roll(192),y=126+Roll(127);
                for(int j=0;j<10;j++){
                    int dy=j*(17-j)/19;
                    Rect(x-j,y-dy,2,2,old);Rect(x+j,y-dy,2,2,old);
                }
            }
            // A swallowtail pennant and rigging over the foreground canal.
            Rect(1367,504,3,92,wall);
            for(int y=0;y<17;y++)Span(1370,1418+Mathf.Abs(y-8)*2,509+y,Hex(0xd35240));
            for(int j=0;j<60;j++){
                Span(1363-j,1363,527+j,Hex(0xc2a375));
                Span(1375,1376+j*2/3,527+j,Hex(0x875751));
            }
            for(int j=0;j<17;j++)Span(1287+j,1444-j*2,595+j,wall);
            Rect(1297,592,138,3,Hex(0xd2a864));
            // Fade to ink behind the character sheet and field guide.
            for(int y=0;y<height;y++){
                int start=At(0,y);
                for(int x=0;x<width;x++){
                    float dim=Mathf.Max(.97f*Mathf.SmoothStep(0,1,(811-x)/270f),
                        .96f*Mathf.SmoothStep(0,1,(y-557)/163f));
                    pixels[start+x]=Color.Lerp(pixels[start+x],Ink,dim);
                }
            }
            var image=new Texture2D(width,height,TextureFormat.RGBA32,false)
                {wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            image.SetPixels32(pixels);
            image.Apply(false,true);
            return image;
        }
    }
}
