#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "FFOverdrive.h"
#include "FFOverdriveFx.generated.h"

class UMaterialInstanceDynamic;
class UMaterialInterface;
class UPointLightComponent;
class UStaticMeshComponent;

/**
 * Beeld en geluid van Overdrive en de teammodi met een doel: gloeiende kleuren, rookwolkjes, lichtstrepen,
 * ontploffingen en geluiden. Alles wordt in code gemaakt, zonder losse bestanden.
 * Bestaat alleen op clients (en de host).
 */
UCLASS(NotPlaceable)
class FRONTLINEFORGE_API AFFOverdriveFx : public AActor
{
	GENERATED_BODY()

public:
	AFFOverdriveFx();
	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;
	/** nullptr op een dedicated server en in de gewone teammodus. */
	static AFFOverdriveFx* Get(const UWorld* World);

	/** Lichtgevende kleur, eventueel doorzichtig. Gedeeld per kleur. */
	UMaterialInterface* Glow(const FLinearColor& Color, float Alpha);
	/** Gewone, belichte kleur. Gedeeld per kleur. */
	UMaterialInterface* Solid(const FLinearColor& Color);
	/** Materiaal bij een kleurnaam uit FFODPart. */
	UMaterialInterface* PartMaterial(FName Key, const FLinearColor& ItemColor);
	UStaticMeshComponent* MakePart(AActor* Owner, USceneComponent* Parent, const FFODPart& P, UMaterialInterface* M);

	void Puff(const FVector& At, float Size, float Time, const FLinearColor& Color, float Grow);
	void Tracer(const FVector& From, const FVector& To);
	void Boom(const FVector& At);
	void Sound(FName Id, const FVector& At) { Play(Id, &At); }
	void Sound2D(FName Id) { Play(Id, nullptr); }

private:
	struct FPuff { float T = 0.f, Life = 0.f, Size = 0.f, Grow = 1.f; FLinearColor Color; bool bStreak = false; };
	int32 TakePuff();
	void Play(FName Id, const FVector* At);
	void MakeSounds();
	void RunTest(float Dt);

	UPROPERTY() TArray<TObjectPtr<UStaticMesh>> Shapes;       // kubus, cilinder, bol, kegel
	UPROPERTY() TObjectPtr<UMaterialInterface> SolidBase;
	UPROPERTY() TObjectPtr<UMaterialInterface> GlowBase;
	UPROPERTY() TObjectPtr<UMaterialInterface> HazeBase;
	UPROPERTY() TObjectPtr<class UTexture2D> White;
	UPROPERTY() TMap<FString, TObjectPtr<UMaterialInstanceDynamic>> Mats;
	UPROPERTY() TArray<TObjectPtr<UStaticMeshComponent>> PuffParts;
	UPROPERTY() TArray<TObjectPtr<UMaterialInstanceDynamic>> PuffMats;
	UPROPERTY() TObjectPtr<UPointLightComponent> BoomLight;
	UPROPERTY() TObjectPtr<class USoundAttenuation> Falloff;
	TArray<FPuff> Puffs;
	int32 NextPuff = 0;
	TMap<FName, TArray<uint8>> Pcm;
	TArray<TPair<double, TWeakObjectPtr<class UAudioComponent>>> Playing;

	// Zelftest (-odtest): beelden en fps wegschrijven
	double TestStart = 0.0;
	double NextShot = 0.0;
	int32 TestFrames = 0;
	int32 ShotIndex = 0;
	int32 BoomShots = 0;
	double BoomShotAt = 0.0;
};
