using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Frauma.Core {
	/// <include file='Docs/docs.xml' path='docs/member[@name="LatticeDeformJob"]/*'/>
	[BurstCompile]
	struct LatticeDeformJob : IJobParallelFor {
		[ReadOnly] public NativeArray<float3> offsets;
		public int3 resolution;
		public float3 size;
		public Lattice.InterpolationMode interpolation;
		public bool global;
		public float falloff;
		public float4x4 toLattice;
		public float4x4 fromLattice;
		public bool deformNormals;

		public NativeArray<float3> positions;
		public NativeArray<float3> normals;
		public NativeArray<float4> tangents;

		public void Execute(int index) {
			float3 position = positions[index];
			if (!LatticeSolver.Sample(offsets, resolution, size, interpolation, global, falloff, math.transform(toLattice, position), out float3 offset, out float3x3 derivative))
				return;

			float3x3 from = new float3x3(fromLattice);
			positions[index] = position + math.mul(from, offset);
			if (!deformNormals)
				return;

			float3x3 jacobian = float3x3.identity + math.mul(from, math.mul(derivative, new float3x3(toLattice)));
			float3x3 cofactor = new float3x3(math.cross(jacobian.c1, jacobian.c2), math.cross(jacobian.c2, jacobian.c0), math.cross(jacobian.c0, jacobian.c1));
			normals[index] = math.normalizesafe(math.mul(cofactor, normals[index]));
			float4 tangent = tangents[index];
			tangents[index] = new float4(math.normalizesafe(math.mul(jacobian, tangent.xyz)), tangent.w);
		}
	}

	/// <include file='Docs/docs.xml' path='docs/member[@name="LatticeBlendJob"]/*'/>
	[BurstCompile]
	struct LatticeBlendJob : IJobParallelFor {
		[ReadOnly] public NativeArray<float3> restPositions;
		[ReadOnly] public NativeArray<float3> restNormals;
		[ReadOnly] public NativeArray<float4> restTangents;
		[ReadOnly] public NativeArray<float4> colors;
		public float strength;
		public int channel;
		public bool deformNormals;

		public NativeArray<float3> positions;
		public NativeArray<float3> normals;
		public NativeArray<float4> tangents;

		public void Execute(int index) {
			float weight = channel < 0 ? strength : strength * colors[index][channel];
			positions[index] = math.lerp(restPositions[index], positions[index], weight);
			if (!deformNormals)
				return;

			normals[index] = math.normalizesafe(math.lerp(restNormals[index], normals[index], weight));
			float4 tangent = tangents[index];
			tangents[index] = new float4(math.normalizesafe(math.lerp(restTangents[index].xyz, tangent.xyz, weight)), tangent.w);
		}
	}
}
