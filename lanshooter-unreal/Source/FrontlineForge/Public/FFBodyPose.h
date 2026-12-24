#pragma once

#include "CoreMinimal.h"

/**
 * Houding van een speler. Ooghoogte, trefvlakken en model komen allemaal hier
 * vandaan, zodat camera, server en wat anderen zien gelijk lopen. Zelfde maten
 * als BodyPose.cs in de Unity-versie, maar in cm (X vooruit, Y rechts).
 * Low: 0 = staan, 1 = hurken, 2 = liggen. Lean: -1 = links, +1 = rechts.
 */
struct FRONTLINEFORGE_API FFBodyPose
{
	float Low = 0.f;
	float Lean = 0.f;
	float Yaw = 0.f;

	static constexpr float LeanSide = 40.f;      // zo ver gaan hoofd en ogen opzij
	static constexpr float LeanRoll = 10.f;      // graden dat het beeld meekantelt
	static constexpr float ProneHalf = 34.f;     // halve capsulehoogte bij liggen
	static constexpr float ProneBehind = 150.f;  // zo ver steken je benen achter je uit

	/** Hoeveel het leunen telt: liggend niet. */
	float LeanNow() const { return FMath::Clamp(Lean, -1.f, 1.f) * FMath::Clamp(2.f - Low, 0.f, 1.f); }

	/** Ogen, gerekend vanaf de voeten (onderkant van de capsule). */
	FVector Eye(const FVector& Feet) const;

	/** Raakt deze straal de speler? Hoofd = bol, romp en benen = capsules. Afstand in cm. */
	bool RayHits(const FVector& Origin, const FVector& Dir, const FVector& Feet, float& OutDist, bool& bOutHead) const;

private:
	FVector World(const FVector& Feet, FVector Local, float Side) const;
};
