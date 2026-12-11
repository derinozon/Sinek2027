using Unity.Collections;
using Unity.Mathematics;

namespace Frauma.Core {
	/// <include file='Docs/docs.xml' path='docs/member[@name="LatticeSolver"]/*'/>
	public static class LatticeSolver {
		/// <include file='Docs/docs.xml' path='docs/member[@name="LatticeSolver.Sample"]/*'/>
		public static bool Sample(NativeArray<float3> offsets, int3 resolution, float3 size, Lattice.InterpolationMode interpolation, bool global, float falloff, float3 point, out float3 offset, out float3x3 derivative) {
			float3 half = size * 0.5f;
			float3 inside = math.clamp(point, -half, half);
			float3 outside = point - inside;
			float weight = 1f;
			float3 weightGradient = 0f;
			if (!global) {
				float distanceSq = math.lengthsq(outside);
				if (distanceSq > 0f) {
					if (distanceSq >= falloff * falloff) {
						offset = 0f;
						derivative = float3x3.zero;
						return false;
					}
					float x = math.sqrt(distanceSq) / falloff;
					weight = 1f - x * x * (3f - 2f * x);
					weightGradient = outside * (-6f * (1f - x) / (falloff * falloff));
				}
			}

			float3 cells = resolution - 1;
			float3 grid = (inside / size + 0.5f) * cells;
			int3 cell = math.clamp((int3)math.floor(grid), 0, resolution - 2);
			float3 t = math.saturate(grid - cell);

			float3x3 derivativeT;
			float3 value = interpolation == Lattice.InterpolationMode.Cubic
				? SampleCubic(offsets, resolution, cell, t, out derivativeT)
				: SampleLinear(offsets, resolution, cell, t, interpolation == Lattice.InterpolationMode.LinearSmooth, out derivativeT);

			float3 scale = math.select(cells / size, 0f, outside != 0f);
			derivative = new float3x3(derivativeT.c0 * scale.x, derivativeT.c1 * scale.y, derivativeT.c2 * scale.z) * weight
				+ new float3x3(value * weightGradient.x, value * weightGradient.y, value * weightGradient.z);
			offset = value * weight;
			return true;
		}

		static float3 SampleLinear(NativeArray<float3> offsets, int3 resolution, int3 cell, float3 t, bool smooth, out float3x3 derivative) {
			float3 s = t;
			float3 ds = 1f;
			if (smooth) {
				s = t * t * (3f - 2f * t);
				ds = 6f * t * (1f - t);
			}

			int stepY = resolution.x;
			int stepZ = resolution.x * resolution.y;
			int i = cell.x + cell.y * stepY + cell.z * stepZ;
			float3 o000 = offsets[i];
			float3 o100 = offsets[i + 1];
			float3 o010 = offsets[i + stepY];
			float3 o110 = offsets[i + 1 + stepY];
			float3 o001 = offsets[i + stepZ];
			float3 o101 = offsets[i + 1 + stepZ];
			float3 o011 = offsets[i + stepY + stepZ];
			float3 o111 = offsets[i + 1 + stepY + stepZ];

			float3 x00 = math.lerp(o000, o100, s.x);
			float3 x10 = math.lerp(o010, o110, s.x);
			float3 x01 = math.lerp(o001, o101, s.x);
			float3 x11 = math.lerp(o011, o111, s.x);
			float3 y0 = math.lerp(x00, x10, s.y);
			float3 y1 = math.lerp(x01, x11, s.y);

			float3 dx = math.lerp(math.lerp(o100 - o000, o110 - o010, s.y), math.lerp(o101 - o001, o111 - o011, s.y), s.z);
			float3 dy = math.lerp(x10 - x00, x11 - x01, s.z);
			float3 dz = y1 - y0;
			derivative = new float3x3(dx * ds.x, dy * ds.y, dz * ds.z);
			return math.lerp(y0, y1, s.z);
		}

		static float3 SampleCubic(NativeArray<float3> offsets, int3 resolution, int3 cell, float3 t, out float3x3 derivative) {
			CatmullRom(t.x, out float4 wx, out float4 dwx);
			CatmullRom(t.y, out float4 wy, out float4 dwy);
			CatmullRom(t.z, out float4 wz, out float4 dwz);

			float3 value = 0f;
			float3 dx = 0f;
			float3 dy = 0f;
			float3 dz = 0f;
			for (int c = 0; c < 4; c++) {
				int z = math.clamp(cell.z + c - 1, 0, resolution.z - 1);
				float3 planeValue = 0f;
				float3 planeDx = 0f;
				float3 planeDy = 0f;
				for (int b = 0; b < 4; b++) {
					int y = math.clamp(cell.y + b - 1, 0, resolution.y - 1);
					int row = (y + z * resolution.y) * resolution.x;
					float3 rowValue = 0f;
					float3 rowDx = 0f;
					for (int a = 0; a < 4; a++) {
						float3 offset = offsets[row + math.clamp(cell.x + a - 1, 0, resolution.x - 1)];
						rowValue += wx[a] * offset;
						rowDx += dwx[a] * offset;
					}
					planeValue += wy[b] * rowValue;
					planeDx += wy[b] * rowDx;
					planeDy += dwy[b] * rowValue;
				}
				value += wz[c] * planeValue;
				dx += wz[c] * planeDx;
				dy += wz[c] * planeDy;
				dz += dwz[c] * planeValue;
			}
			derivative = new float3x3(dx, dy, dz);
			return value;
		}

		static void CatmullRom(float t, out float4 weights, out float4 derivatives) {
			float t2 = t * t;
			float t3 = t2 * t;
			weights = 0.5f * new float4(-t3 + 2f * t2 - t, 3f * t3 - 5f * t2 + 2f, -3f * t3 + 4f * t2 + t, t3 - t2);
			derivatives = 0.5f * new float4(-3f * t2 + 4f * t - 1f, 9f * t2 - 10f * t, -9f * t2 + 8f * t + 1f, 3f * t2 - 2f * t);
		}
	}
}
