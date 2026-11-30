// Re-colours the ruins block art for a biome: turns it greyscale, then tints it.
// A plain Modulate only multiplies, which can't turn the teal blocks red for the Lava Deep.
shader_type canvas_item;

uniform vec4 tint : source_color = vec4(1.0);
uniform float brightness = 2.0;

void fragment() {
	vec4 c = texture(TEXTURE, UV);
	float grey = dot(c.rgb, vec3(0.299, 0.587, 0.114));
	COLOR = vec4(grey * tint.rgb * brightness, c.a);
}
