#ifndef GARDEN_BODY_PICTURE
#define GARDEN_BODY_PICTURE

// the picture a body shows, read from a square of light over it (PixelLight.Read hands it over), so its own pixels lie right where the
// body itself draws them, however big its art is and wherever it is turned to. here: game pixels from the square's bottom left corner.
// BODY_PICTURE goes among the material's numbers

// _Cell: the picture's place in its sheet and its size, in the sheet's pixels. _SheetSize: one over the sheet's. _ToCell and _From: how
// far a game pixel goes in the sheet, and where the square's corner is there, from the picture's own corner
#define BODY_PICTURE float4 _Cell; float4 _SheetSize; float4 _ToCell; float4 _From;

TEXTURE2D(_Sheet);
SAMPLER(sampler_Sheet);

#define BODY_CELL(here) (_From.xy + float2(dot(_ToCell.xy, here), dot(_ToCell.zw, here)))

// nothing outside its own picture, so no neighbour of the sheet shows up
float4 BodyPictureAt(float2 cell, float4 place, float2 sheet)
{
    if (cell.x < 0.0 || cell.y < 0.0 || cell.x >= place.z || cell.y >= place.w) return float4(0.0, 0.0, 0.0, 0.0);
    return SAMPLE_TEXTURE2D_LOD(_Sheet, sampler_Sheet, (place.xy + cell) * sheet, 0);
}

#endif
