// Gebakken licht: per pixel uit de lichtkaart (muren, vloeren) of per hoekpunt (meubels, groen).
// Geen lampen of schaduwen tijdens het spelen, dus snel op een Intel UHD 630.
// De varianten (gebakken_*.gdshader) zetten met #define aan wat een materiaal nodig heeft.
uniform sampler2D kleur : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform vec3 tint = vec3(1.0);
uniform vec3 gloed = vec3(0.0);
uniform float ruw = 0.8;
uniform float metaal = 0.0;
#ifdef LICHTKAART
uniform sampler2D lichtkaart : filter_linear, repeat_disable;
#endif
#ifdef NORMAAL
uniform sampler2D normaal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform float normaal_sterkte = 1.0;
#endif
#ifdef SPIEGEL
uniform sampler2D spiegel : filter_linear_mipmap, repeat_enable;
uniform sampler2D glad : filter_linear_mipmap, repeat_enable, hint_default_white;
#endif
#ifdef GLAS
uniform float dekking = 0.25;
#endif

const float BEREIK = 8.0;                         // zelfde als RANGE in naar_godot.py
const vec3 LICHTRICHTING = vec3(0.37, 0.83, 0.42); // overheersende richting, voor reliëf in gebakken licht

vec3 uitpakken(vec3 c) { return c * c * BEREIK; }

void fragment() {
	vec4 t = texture(kleur, UV);
#ifdef UITGEKNIPT
	if (t.a < 0.4) discard;
#endif
	vec3 basis = t.rgb * tint;
#ifdef LICHTKAART
	vec3 licht = uitpakken(texture(lichtkaart, UV2).rgb);
#else
	vec3 licht = uitpakken(COLOR.rgb);
#endif
	licht = pow(licht, vec3(0.65));
	licht *= 1.5 / (1.0 + 0.45 * dot(licht, vec3(0.333)));   // schaduwen iets lichter, zoals een camera ze laat zien
	vec3 n = NORMAL;
#ifdef NORMAAL
	vec3 nt = texture(normaal, UV).xyz * 2.0 - 1.0;
	nt.z = sqrt(max(0.0, 1.0 - dot(nt.xy, nt.xy)));
	nt.xy *= normaal_sterkte;
	n = normalize(TANGENT * nt.x + BINORMAL * nt.y + NORMAL * nt.z);
	vec3 l = normalize((VIEW_MATRIX * vec4(LICHTRICHTING, 0.0)).xyz);
	licht *= clamp((dot(n, l) + 1.3) / (dot(NORMAL, l) + 1.3), 0.4, 1.7);
#endif
	vec3 uit = (basis * (1.0 - metaal) + 0.035) * licht + gloed;   // 0,035 = zwakke glans die elk oppervlak heeft
#ifdef SPIEGEL
	float g = clamp((1.0 - ruw) * texture(glad, UV).r, 0.0, 1.0);
	vec3 r = normalize((INV_VIEW_MATRIX * vec4(reflect(-VIEW, n), 0.0)).xyz);
	vec2 puv = vec2(atan(r.x, -r.z) / TAU + 0.5, acos(clamp(r.y, -1.0, 1.0)) / PI);
	vec3 s = uitpakken(textureLod(spiegel, puv, (1.0 - g) * 6.0).rgb);
	float f = 0.04 + 0.96 * pow(1.0 - clamp(dot(n, VIEW), 0.0, 1.0), 5.0);
	// Donkere hoeken spiegelen minder: demp met het gebakken licht
	float demp = clamp(dot(licht, vec3(0.6)), 0.15, 1.0);
	uit += s * demp * (mix(vec3(f) * g, basis, metaal));
#endif
	ALBEDO = uit;
#ifdef GLAS
	ALPHA = clamp(dekking * 0.5 + f, 0.0, 1.0);
	ALBEDO = mix(tint * 0.3, s, clamp(f * 2.0, 0.2, 1.0));
#endif
}
