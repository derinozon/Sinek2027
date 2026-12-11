#include "ShaderApiReflectionSupport.hlsl"

// #ifndef SMEAR_INCLUDE
// #define SMEAR_INCLUDE

// void Smear_float(
//     float3 WorldPos, 
//     float3 Position, 
//     float3 PrevPosition, 
//     float MaxStretch, 
//     out float3 Offset)
// {
//     // The vector of movement since the last frame
//     float3 movementVec = Position - PrevPosition;
    
//     // Vector from the object's center to the current vertex
//     float3 vertexDir = WorldPos - Position;

//     // 1. Identify if the vertex is "behind" the movement
//     // Normalize to get directions, then Dot Product
//     float3 dirMove = normalize(movementVec);
//     float3 dirVertex = normalize(vertexDir);
//     float d = dot(dirMove, dirVertex);

//     // 2. Create the mask
//     // We only want values where the dot product is negative (behind the move)
//     // -clamp(d, -1, 0) turns -1 (directly behind) into 1, and 0 (side/front) into 0
//     float mask = -clamp(d, -1.0, 0.0);
    
//     // Safety check: if the object isn't moving, don't smear
//     mask *= step(0.0001, length(movementVec));

//     // 3. Limit the stretch distance
//     // Prevents the mesh from turning into a giant spike if it teleports
//     float3 cappedMovement = clamp(movementVec, -MaxStretch, MaxStretch);

//     // 4. Calculate final displacement
//     // We pull the vertex in the opposite direction of movement
//     Offset = -cappedMovement * mask;
// }

// #endif


// GPT One //

// #ifndef SMEAR_INCLUDE
// #define SMEAR_INCLUDE

// void Smear_float(
//     float3 WorldPos,
//     float3 Position,
//     float3 PrevPosition,
//     float MaxStretch,
//     float3 ObjectPos,
//     out float3 Offset)
// {
//     float3 movementWS = Position - PrevPosition;
//     float3 movementOS = TransformWorldToObjectDir(movementWS);

//     float len = length(movementOS);

//     // If not moving, do nothing
//     if (len < 1e-5)
//     {
//         Offset = float3(0,0,0);
//         return;
//     }

//     float3 dirMove = movementOS / len;
//     float3 dirVertex = normalize(ObjectPos);

//     float d = dot(dirMove, dirVertex);

//     float mask = saturate(-d);

//     // Velocity controls smear strength
//     float velocityFactor = saturate(len / MaxStretch);

//     Offset = -dirMove * velocityFactor * MaxStretch * mask;
// }

// #endif

// GPT 2 //
// #ifndef SMEAR_INCLUDE
// #define SMEAR_INCLUDE

// void Smear_float(
//     float3 WorldPos,
//     float3 Position,
//     float3 PrevPosition,
//     float MaxStretch,
//     float3 ObjectPos,
//     out float3 Offset)
// {
//     // World velocity
//     float3 velocityWS = Position - PrevPosition;

//     // Convert to object space
//     float3 velocityOS = TransformWorldToObjectDir(velocityWS);

//     float speed = length(velocityOS);

//     // No movement = no smear
//     if (speed < 1e-5)
//     {
//         Offset = float3(0,0,0);
//         return;
//     }

//     float3 velDir = velocityOS / speed;

//     // Vertex direction from center
//     float3 vertexDir = normalize(ObjectPos);

//     // Projection of vertex onto velocity direction
//     float projection = dot(vertexDir, velDir);

//     // Only smear vertices behind movement
//     float mask = saturate(-projection);

//     // Velocity controls smear strength
//     float velocityFactor = saturate(speed / MaxStretch);

//     float smearAmount = velocityFactor * MaxStretch * mask;

//     Offset = -velDir * smearAmount;
// }

// #endif

#ifndef FRAUMA_SMEAR_INCLUDE
#define FRAUMA_SMEAR_INCLUDE

/// <funchints>
///     <sg:ProviderKey>Frauma.Sinek.Smear</sg:ProviderKey>
///     <sg:DisplayName>Smear</sg:DisplayName>
///     <sg:SearchCategory>Frauma/Deformation</sg:SearchCategory>
///     <sg:SearchName>Smear</sg:SearchName>
///     <sg:SearchTerms>Smear, Motion, Stretch, Vertex</sg:SearchTerms>
/// </funchints>
UNITY_EXPORT_REFLECTION
void Smear(
    float3 WorldPos,
    float3 Position,
    float3 PrevPosition,
    float MaxStretch,
    float3 ObjectPos,
    out float3 Offset)
{
    float3 velocityWS = Position - PrevPosition;
    float3 velocityOS = TransformWorldToObjectDir(velocityWS, false);

    float speed = length(velocityOS);

    // No motion → no smear
    if (speed < 1e-5)
    {
        Offset = float3(0,0,0);
        return;
    }

    // Direction only for orientation
    float3 velDir = velocityOS / speed;

    // Vertex direction
    float3 vertexDir = normalize(ObjectPos);

    // Which vertices are behind motion
    float projection = dot(vertexDir, velDir);
    float mask = saturate(-projection);

    // Smear distance based on speed
    float smearDistance = min(speed, MaxStretch);

    Offset = -velDir * smearDistance * mask;
}

#endif