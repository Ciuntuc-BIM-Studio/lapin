/**
 * The sky behind the model and its light (render3d.ts): three.js's Preetham sky as it was in r182
 * (examples/jsm/objects/Sky.js, MIT, Copyright © 2010-2026 three.js authors), kept here as Lapin's own copy.
 * three r183 dropped the sky's gamma (its look changed past any parameter) and r186 its "up" uniform
 * (always +Y): Lapin's world is Z-up, and the realistic view keeps the sky its users know.
 */

import { BackSide, BoxGeometry, Mesh, ShaderMaterial, UniformsUtils, Vector2, Vector3 } from 'three';

const SkyShader = {

	name: 'SkyShader',

	uniforms: {
		'turbidity': { value: 2 },
		'rayleigh': { value: 1 },
		'mieCoefficient': { value: 0.005 },
		'mieDirectionalG': { value: 0.8 },
		'sunPosition': { value: new Vector3() },
		'up': { value: new Vector3( 0, 1, 0 ) },
		// Lapin's night (docs/plan-render.md, S2): the day's sky scaled, a night blue and the stars added; 1, 0, 0 draw the r182 sky as it was.
		'skyGain': { value: 1 },
		'nightAdd': { value: new Vector3() },
		'starLevel': { value: 0 },
		// Lapin's path tracer (docs/plan-render.md, S4) draws the sky without its sun's disc and lays its own sun in, of a known size and light.
		'sunDisc': { value: 1 },
		// Lapin's clouds and landscape (skyScene.ts, render3d.ts): all off draws the sky as it was. Lapin's world is Z-up.
		// The clouds: a map baked over the upper half of the sky (clouds.ts: opacity, sunlight through, thickness), lit here.
		'cloudOn': { value: 0 },
		'cloudMap': { value: null },
		'cloudSun': { value: new Vector3() },
		// The user's own sky: 1 a panorama (equirectangular, the whole sphere), 2 a picture over the dome (its foot on the horizon).
		'skyImageOn': { value: 0 },
		'skyImage': { value: null },
		'skyImageGain': { value: 1 },
		// The landscape on the horizon: its colours (alpha what it covers) and how far each texel is, in a band of
		// elevations (radians), turned (a fraction of the circle), repeated (a photo strip), its top faded (a photo's sky).
		'landOn': { value: 0 },
		'landMap': { value: null },
		'landFar': { value: null },
		'landBand': { value: new Vector2( - 0.1745, 0.2443 ) },
		'landTurn': { value: 0 },
		'landRepeat': { value: 1 },
		'landFade': { value: 0 },
		'landHaze': { value: 0.5 },
		'landLight': { value: new Vector3( 1, 1, 1 ) }
	},

	vertexShader: /* glsl */`
		uniform vec3 sunPosition;
		uniform float rayleigh;
		uniform float turbidity;
		uniform float mieCoefficient;
		uniform vec3 up;
		uniform float skyGain;
		uniform vec3 nightAdd;
		uniform float starLevel;

		varying vec3 vWorldPosition;
		varying vec3 vSunDirection;
		varying float vSunfade;
		varying vec3 vBetaR;
		varying vec3 vBetaM;
		varying float vSunE;

		// constants for atmospheric scattering
		const float e = 2.71828182845904523536028747135266249775724709369995957;
		const float pi = 3.141592653589793238462643383279502884197169;

		// wavelength of used primaries, according to preetham
		const vec3 lambda = vec3( 680E-9, 550E-9, 450E-9 );
		// this pre-calculation replaces older TotalRayleigh(vec3 lambda) function:
		// (8.0 * pow(pi, 3.0) * pow(pow(n, 2.0) - 1.0, 2.0) * (6.0 + 3.0 * pn)) / (3.0 * N * pow(lambda, vec3(4.0)) * (6.0 - 7.0 * pn))
		const vec3 totalRayleigh = vec3( 5.804542996261093E-6, 1.3562911419845635E-5, 3.0265902468824876E-5 );

		// mie stuff
		// K coefficient for the primaries
		const float v = 4.0;
		const vec3 K = vec3( 0.686, 0.678, 0.666 );
		// MieConst = pi * pow( ( 2.0 * pi ) / lambda, vec3( v - 2.0 ) ) * K
		const vec3 MieConst = vec3( 1.8399918514433978E14, 2.7798023919660528E14, 4.0790479543861094E14 );

		// earth shadow hack
		// cutoffAngle = pi / 1.95;
		const float cutoffAngle = 1.6110731556870734;
		const float steepness = 1.5;
		const float EE = 1000.0;

		float sunIntensity( float zenithAngleCos ) {
			zenithAngleCos = clamp( zenithAngleCos, -1.0, 1.0 );
			return EE * max( 0.0, 1.0 - pow( e, -( ( cutoffAngle - acos( zenithAngleCos ) ) / steepness ) ) );
		}

		vec3 totalMie( float T ) {
			float c = ( 0.2 * T ) * 10E-18;
			return 0.434 * c * MieConst;
		}

		void main() {

			vec4 worldPosition = modelMatrix * vec4( position, 1.0 );
			vWorldPosition = worldPosition.xyz;

			gl_Position = projectionMatrix * modelViewMatrix * vec4( position, 1.0 );
			gl_Position.z = gl_Position.w; // set z to camera.far

			vSunDirection = normalize( sunPosition );

			vSunE = sunIntensity( dot( vSunDirection, up ) );

			vSunfade = 1.0 - clamp( 1.0 - exp( ( sunPosition.y / 450000.0 ) ), 0.0, 1.0 );

			float rayleighCoefficient = rayleigh - ( 1.0 * ( 1.0 - vSunfade ) );

			// extinction (absorption + out scattering)
			// rayleigh coefficients
			vBetaR = totalRayleigh * rayleighCoefficient;

			// mie coefficients
			vBetaM = totalMie( turbidity ) * mieCoefficient;

		}`,

	fragmentShader: /* glsl */`
		varying vec3 vWorldPosition;
		varying vec3 vSunDirection;
		varying float vSunfade;
		varying vec3 vBetaR;
		varying vec3 vBetaM;
		varying float vSunE;

		uniform float mieDirectionalG;
		uniform vec3 up;
		uniform float skyGain;
		uniform vec3 nightAdd;
		uniform float starLevel;
		uniform float sunDisc;
		uniform float cloudOn;
		uniform sampler2D cloudMap;
		uniform vec3 cloudSun;
		uniform float skyImageOn;
		uniform sampler2D skyImage;
		uniform float skyImageGain;
		uniform float landOn;
		uniform sampler2D landMap;
		uniform sampler2D landFar;
		uniform vec2 landBand;
		uniform float landTurn;
		uniform float landRepeat;
		uniform float landFade;
		uniform float landHaze;
		uniform vec3 landLight;

		// constants for atmospheric scattering
		const float pi = 3.141592653589793238462643383279502884197169;

		const float n = 1.0003; // refractive index of air
		const float N = 2.545E25; // number of molecules per unit volume for air at 288.15K and 1013mb (sea level -45 celsius)

		// optical length at zenith for molecules
		const float rayleighZenithLength = 8.4E3;
		const float mieZenithLength = 1.25E3;
		// 66 arc seconds -> degrees, and the cosine of that
		const float sunAngularDiameterCos = 0.999956676946448443553574619906976478926848692873900859324;

		// 3.0 / ( 16.0 * pi )
		const float THREE_OVER_SIXTEENPI = 0.05968310365946075;
		// 1.0 / ( 4.0 * pi )
		const float ONE_OVER_FOURPI = 0.07957747154594767;

		float rayleighPhase( float cosTheta ) {
			return THREE_OVER_SIXTEENPI * ( 1.0 + pow( cosTheta, 2.0 ) );
		}

		float hgPhase( float cosTheta, float g ) {
			float g2 = pow( g, 2.0 );
			float inverse = 1.0 / pow( 1.0 - 2.0 * g * cosTheta + g2, 1.5 );
			return ONE_OVER_FOURPI * ( ( 1.0 - g2 ) * inverse );
		}

		void main() {

			vec3 direction = normalize( vWorldPosition - cameraPosition );

			// optical length
			// cutoff angle at 90 to avoid singularity in next formula.
			float zenithAngle = acos( max( 0.0, dot( up, direction ) ) );
			float inverse = 1.0 / ( cos( zenithAngle ) + 0.15 * pow( 93.885 - ( ( zenithAngle * 180.0 ) / pi ), -1.253 ) );
			float sR = rayleighZenithLength * inverse;
			float sM = mieZenithLength * inverse;

			// combined extinction factor
			vec3 Fex = exp( -( vBetaR * sR + vBetaM * sM ) );

			// in scattering
			float cosTheta = dot( direction, vSunDirection );

			float rPhase = rayleighPhase( cosTheta * 0.5 + 0.5 );
			vec3 betaRTheta = vBetaR * rPhase;

			float mPhase = hgPhase( cosTheta, mieDirectionalG );
			vec3 betaMTheta = vBetaM * mPhase;

			vec3 Lin = pow( vSunE * ( ( betaRTheta + betaMTheta ) / ( vBetaR + vBetaM ) ) * ( 1.0 - Fex ), vec3( 1.5 ) );
			Lin *= mix( vec3( 1.0 ), pow( vSunE * ( ( betaRTheta + betaMTheta ) / ( vBetaR + vBetaM ) ) * Fex, vec3( 1.0 / 2.0 ) ), clamp( pow( 1.0 - dot( up, vSunDirection ), 5.0 ), 0.0, 1.0 ) );

			// nightsky
			float theta = acos( direction.y ); // elevation --> y-axis, [-pi/2, pi/2]
			float phi = atan( direction.z, direction.x ); // azimuth --> x-axis [-pi/2, pi/2]
			vec2 uv = vec2( phi, theta ) / vec2( 2.0 * pi, pi ) + vec2( 0.5, 0.0 );
			vec3 L0 = vec3( 0.1 ) * Fex;

			// composition + solar disc
			float sundisk = smoothstep( sunAngularDiameterCos, sunAngularDiameterCos + 0.00002, cosTheta );
			L0 += ( vSunE * 19000.0 * Fex ) * sundisk * sunDisc;

			vec3 texColor = ( Lin + L0 ) * 0.04 + vec3( 0.0, 0.0003, 0.00075 );

			vec3 retColor = pow( texColor, vec3( 1.0 / ( 1.2 + ( 1.2 * vSunfade ) ) ) );

			// Lapin: the clouds, the user's sky and the landscape (none of them: the sky as it was, to the bit).
			float lapinCover = 0.0;
			vec4 lapinLand = vec4( 0.0 );
			float lapinHaze = 0.0;
			if ( cloudOn > 0.5 || skyImageOn > 0.5 || landOn > 0.5 ) {
				// The sky without its sun's disc: the light on the clouds' shaded sides, the haze the hills fade into.
				vec3 base = pow( ( Lin + vec3( 0.1 ) * Fex ) * 0.04 + vec3( 0.0, 0.0003, 0.00075 ), vec3( 1.0 / ( 1.2 + ( 1.2 * vSunfade ) ) ) );
				vec3 disc = retColor - base;
				float h = dot( up, direction );
				float azimuth = atan( direction.y, direction.x ) / ( 2.0 * pi ) + 0.5;
				if ( skyImageOn > 0.5 ) {
					float v = skyImageOn < 1.5 ? asin( clamp( h, - 1.0, 1.0 ) ) / pi + 0.5 : clamp( asin( clamp( h, 0.0, 1.0 ) ) / ( 0.5 * pi ), 0.0, 1.0 );
					base = texture2D( skyImage, vec2( azimuth, v ) ).rgb * skyImageGain;
					retColor = base;
					disc = vec3( 0.0 );
				}
				if ( cloudOn > 0.5 && h > - 0.01 ) {
					// The upper half of the sky as the map lays it (Lambert's equal-area projection round the zenith).
					vec2 q = direction.xy * sqrt( 2.0 / ( 1.0 + max( h, 0.0 ) ) );
					vec4 cm = texture2D( cloudMap, q * 0.35355339 + 0.5 );
					float a = cm.r * smoothstep( 0.0, 0.04, h );
					// Their shaded sides take the sky's light, greyed; their sunlit sides the sun's, brighter towards it through thin edges.
					float grey = dot( base, vec3( 0.2126, 0.7152, 0.0722 ) );
					vec3 shade = mix( base, vec3( grey ), 0.6 ) * ( 0.75 + 0.3 * cm.g ) * ( 1.0 - 0.35 * cm.b );
					float towards = hgPhase( cosTheta, 0.6 ) * 4.0 * pi;
					vec3 lit = cloudSun * cm.g * ( 0.75 + 0.35 * towards * ( 1.0 - cm.b ) );
					vec3 cloud = shade + lit;
					// The far ones fade into the horizon's haze.
					cloud = mix( cloud, base, ( 1.0 - smoothstep( 0.0, 0.25, h ) ) * 0.55 );
					retColor = mix( base, cloud, a ) + disc * pow( 1.0 - a, 4.0 );
					lapinCover = a;
				}
				if ( landOn > 0.5 ) {
					float el = asin( clamp( h, - 1.0, 1.0 ) );
					float v = ( el - landBand.x ) / ( landBand.y - landBand.x );
					if ( v < 1.0 ) {
						vec2 luv = vec2( ( azimuth + landTurn ) * landRepeat, max( v, 0.0 ) );
						vec4 land = texture2D( landMap, luv );
						float far = texture2D( landFar, luv ).r;
						// Lit as the ground is, then lost in the air's haze by how far it is: the far ridges nearly the sky's colour.
						lapinHaze = clamp( landHaze * far * far * 1.5, 0.0, 0.96 );
						lapinLand = vec4( mix( land.rgb * landLight, base, lapinHaze ), land.a * ( landFade > 0.0 ? 1.0 - smoothstep( 1.0 - landFade, 1.0, v ) : 1.0 ) );
						lapinCover = max( lapinCover, lapinLand.a );
					}
				}
			}

			// Lapin: the night's sky (its stars a hash of the direction, above the horizon only, not behind a cloud or a hill).
			retColor = retColor * skyGain + nightAdd;
			// The landscape at night: dark as the ground, only its haze taking the night sky's blue.
			if ( lapinLand.a > 0.0 ) retColor = mix( retColor, lapinLand.rgb * skyGain + nightAdd * lapinHaze, lapinLand.a );
			if ( starLevel > 0.0 && dot( up, direction ) > 0.02 ) {
				vec3 q = floor( direction * 420.0 );
				float h = fract( sin( dot( q, vec3( 12.9898, 78.233, 45.164 ) ) ) * 43758.5453 );
				retColor += vec3( starLevel * smoothstep( 0.9975, 1.0, h ) ) * ( 1.0 - lapinCover );
			}

			gl_FragColor = vec4( retColor, 1.0 );

			#include <tonemapping_fragment>
			#include <colorspace_fragment>

		}`

};

/** A skydome (a box drawn at the far plane), z up through the `up` uniform. WebGLRenderer only. */
export class Sky extends Mesh<BoxGeometry, ShaderMaterial> {
  readonly isSky = true;

  constructor() {
    super(new BoxGeometry(1, 1, 1), new ShaderMaterial({
      name: SkyShader.name,
      uniforms: UniformsUtils.clone(SkyShader.uniforms),
      vertexShader: SkyShader.vertexShader,
      fragmentShader: SkyShader.fragmentShader,
      side: BackSide,
      depthWrite: false,
    }));
  }
}
