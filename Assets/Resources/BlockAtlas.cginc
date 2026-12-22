// Where things are in the block atlas, counted in blocks (set by BlockAtlas.Create for the world's atlas).
float4 _AtlasGrid;                  // columns, rows
float4 _WaterSheet;                 // first column, first row, one past the last column, one past the last row
float2 AtlasCell(float2 uv) { return floor(uv * _AtlasGrid.xy); }

// Crisp pixels up close, and a short blend where one mip level hands over to the next: otherwise a line runs over the
// ground there and moves along with the player. size = the texture's width and height in pixels.
float4 AtlasColour(sampler2D atlas, float2 uv, float2 size)
{
    float2 dx = ddx(uv) * size, dy = ddy(uv) * size;
    float lod = max(0.0, 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1e-8)));
    float level = floor(lod);
    return lerp(tex2Dlod(atlas, float4(uv, 0, level)), tex2Dlod(atlas, float4(uv, 0, level + 1.0)), saturate((lod - level) * 2.0 - 0.5));
}

bool AtlasIn(float2 cell, float4 area) { return all(cell >= area.xy) && all(cell < area.zw); }
