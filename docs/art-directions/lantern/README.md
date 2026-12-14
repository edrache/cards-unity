# The lantern at the bend

Three static directions for the same overhead encounter. The single light reveals a chain, a pressure plate, worn bedrock and a few coins through a gap. The diagonal shadow at the corner conceals most of the chest. Keep the floor continuous across tile boundaries. The four-point plate should stand out by its regular cut and recessed mark.

[Ink engraving](01-ink.png) · [Limited-palette pixel art](02-pixel.png) · [Painted colour](03-painted.png)

These are concept illustrations based on a visibility blockout. Their shadows and highlights are illustrative. None of the images is a screenshot of a running Unity shader.

## Material studies

| Object | Base colour with alpha | Tangent normal (+Y) | Static comparison |
| --- | --- | --- | --- |
| Stone pressure plate | [Albedo](plate-albedo.png) | [Normal](plate-normal.png) | [Lighting](plate-light.png) |
| Iron wall ring | [Albedo](iron-albedo.png) | [Normal](iron-normal.png) | [Lighting](iron-light.png) |

Each 384 × 384 pair shares a footprint and centre. The preview columns move a point light from left to right. The upper row maps shading to ink hatching, the lower row to stepped colours. These offline samples use the same surface normals for both styles. They demonstrate local relief only.

## Unity integration notes

Keep the orthographic camera fixed. Test a lit sprite with its normal texture assigned as the secondary texture named _NormalMap. Check its orientation with a moving lantern. The Gym lantern currently has normal map quality Disabled. Test Accurate on the lantern for this material comparison. Keep the existing visibility and shadow casting logic independent from surface normals. Mask occluded areas to black even when the lightest ink or palette treatment would otherwise lift them. Test the final sprite size for flicker along bevels and metal edges.
