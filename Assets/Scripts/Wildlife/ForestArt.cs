using UnityEngine;

namespace Autonomia
{
    static class ForestArt
    {
        static Color32 Tint(int rgb, float scale) => new Color32(
            (byte)((rgb >> 16) * scale), (byte)(((rgb >> 8) & 255) * scale), (byte)((rgb & 255) * scale), 255);

        // Painted once into the existing atlas. Keep the two bark directions in sync.
        public static void Paint(Color32[] pixels, int size)
        {
            int stride = BlockInfo.TileCount * size;
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                int x = i*16/size, y = j*16/size;
                int p = j*stride + BlockInfo.ForestTile*size + i;
                uint r = Noise.Mix((uint)(x + 31*y + 53));
                float grain = .90f + (r%21)*.01f;
                pixels[p] = Tint(0xfafafa, .96f + .01f*(r%5));

                float lichen = Noise.Gradient(x*.28f,y*.28f,764) + .08f*(int)(r%3);
                var moss = Tint(lichen > .25f ? 0x92ac45 : lichen > -.03f ? 0x648638 : 0x415f2a, grain);
                float facet = Noise.Gradient(x*.15f,y*.13f,761);
                int seam = x + (y < 6 ? y/2 : 3 - (y-6)/3);
                int stone = seam == 6 && y < 12 ? 0x52534e : facet > .14f ? 0xaba899 :
                    facet < -.2f ? 0x747875 : 0x90918a;
                var rock = Tint(stone,grain);
                pixels[p+size] = lichen > -.16f ? moss : rock;
                pixels[p+2*size] = y + 6*lichen > 13 ? moss : rock;
                pixels[p+6*size] = rock;

                int strip = (x + (y > 8 && x < 6 ? 1 : 0)) % 16;
                uint band = Noise.Mix((uint)(strip + 37*(y/5)));
                int wood = strip == 2 || strip == 11 || band%9 == 0 ? 0x43382e :
                    band%4 == 0 ? 0x96826b : strip%3 == 0 ? 0x786551 : 0x604f40;
                if (x >= 6 && x <= 8 && y >= 4+x-6 && y < 13) wood = x == 6 ? 0x8e7254 : 0xb29a73;
                var bark = Tint(wood,grain);
                pixels[p+3*size] = bark;
                pixels[i*stride+(BlockInfo.ForestTile+4)*size+j] = bark;
                int ring = Mathf.Max(Mathf.Abs(x-7),Mathf.Abs(y-8));
                int end = ring >= 7 ? 0x574534 : y == 7 && x > 8 || x == 6 && y > 11 ? 0x5f4b39 :
                    ring%3 == 0 ? 0x937350 : 0xc3a17a;
                pixels[p+5*size] = Tint(end,grain);
            }
        }
    }

    public static partial class ChunkMesher
    {
        // Taper only exposed rock edges. Every face sharing a corner gets the same
        // offset, and corners against the ground or a player block stay on the grid.
        static Vector3 RockCorner(Chunk c, Around world, Vector3 p)
        {
            int x = (int)p.x, y = (int)p.y, z = (int)p.z;
            int dx = 0, dz = 0, count = 0, over = 0;
            for (int i = -1; i <= 0; i++)
            for (int j = -1; j <= 0; j++)
            for (int k = -1; k <= 0; k++)
            {
                var b = Neighbour(c, world, x+i, y+j, z+k);
                if (b == BlockType.MossyRock)
                {
                    dx += i*2+1;
                    dz += k*2+1;
                    count++;
                    if (j == 0) over++;
                }
                else if (BlockInfo.IsOpaque(b)) return p;
            }
            uint h = Noise.Mix((uint)(x*73856093 ^ y*19349663 ^ z*83492791));
            float inset = (over == 0 ? .12f : .045f) + .011f*(h&15);
            return p + new Vector3(dx*inset/count, over == 0 ? -.05f-.01f*((h>>4)&15) : 0, dz*inset/count);
        }

        // Use the ordinary box mesher and a neutral swatch so petals and seed heads need no extra material.
        static void AddForestPlant(Chunk c, BlockType type, int x, int y, int z, float tileW, float pad)
        {
            int wx = c.X*Chunk.S+x, wz = c.Z*Chunk.S+z;
            uint h = Noise.Mix((uint)(wx*73856093) ^ (uint)(wz*83492791));
            void Piece(int rgb, float cx, float cz, float bottom, float top, float rx, float rz, float lean = 0)
            {
                int start = Colors.Count;
                WoodBox(BlockInfo.ForestTile,x,y,z,cx-rx,bottom,cz-rz,cx+rx,top,cz+rz,tileW,pad,bottom <= 0 ? 2 : 0);
                for (int v = start; v < Colors.Count; v++)
                {
                    if (lean != 0 && Verts[v].y > y+bottom+.01f) Verts[v] += new Vector3(lean,0,lean*.4f);
                    int light = Colors[v].r;
                    Colors[v] = new Color32((byte)((rgb>>16)*light/255), (byte)(((rgb>>8)&255)*light/255),
                        (byte)((rgb&255)*light/255),255);
                }
            }

            if (type == BlockType.Reeds)
            {
                for (int k = 0; k < 5; k++)
                {
                    uint r = Noise.Mix(h+(uint)k);
                    float px = .13f+.74f*((r>>8)&255)/255, pz = .13f+.74f*((r>>16)&255)/255;
                    float top = (k < 2 ? .42f : .21f) + .28f*(r&255)/255;
                    float lean = px < .5f ? -.095f : .095f;
                    // Its foot is at the bottom of the block of water below: the wind leaves a foot alone (Resources/LookSway.cginc).
                    Piece(k < 2 ? 0xdbac4e : (r&1)==0 ? 0x87963f : 0xb9ac4a,px,pz,-.996f,top,.029f,.029f,lean);
                    if (k >= 2) continue;
                    Piece(0xc8ae51,px+lean*.55f,pz+lean*.22f,.13f,top-.05f,.036f,.04f,-lean*1.6f);
                    px += lean; pz += lean*.4f;
                    Piece(0xd9983b,px,pz,top,top+.16f,.068f,.063f);
                    Piece(0xffc963,px,pz,top+.16f,top+.29f,.043f,.044f,lean*.35f);
                }
                return;
            }

            uint species = Noise.Mix((uint)(wx/12*7817+wz/12))%4;
            int petals = species == 0 ? 0xfff5dc : species == 1 ? 0x94baff : species == 2 ? 0xf386ab : 0xffcb43;
            float sx = .38f+.24f*(h&15)/15, sz = .38f+.24f*((h>>4)&15)/15;
            float stem = .32f+.22f*((h>>8)&15)/15;
            Piece(0x60843b,sx,sz,0,stem,.034f,.034f);
            Piece(0x80a945,sx-.11f,sz,.10f,.17f,.12f,.067f);
            Piece(0x709a45,sx+.09f,sz+.045f,.18f,.25f,.10f,.06f);
            if (species == 1 || species == 2)
            {
                Piece(species == 1 ? 0x556bd7 : 0xd54676,sx,sz,stem-.036f,stem+.053f,.135f,.135f);
                Piece(petals,sx-.12f,sz-.1f,stem+.045f,stem+.139f,.065f,.068f);
                Piece(petals,sx+.12f,sz+.1f,stem+.045f,stem+.139f,.065f,.068f);
            }
            Piece(petals,sx,sz,stem,stem+.085f,.19f,.072f);
            Piece(petals,sx,sz,stem+.008f,stem+.096f,.074f,.185f);
            Piece(species == 3 ? 0x9c5122 : 0xffb02c,sx,sz,stem+.096f,stem+.154f,.067f,.067f);
        }
    }
}
