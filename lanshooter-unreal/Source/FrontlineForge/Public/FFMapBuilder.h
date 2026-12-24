#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "FFMapBuilder.generated.h"

class UStaticMesh;
class UMaterialInterface;
class UMaterialInstanceDynamic;
class UPointLightComponent;

/**
 * Bouwt de map "Dagbesteding" in code, naar de plattegrond van Meedia
 * Dagbesteding (51,6 x 20,8 m). Zelfde muurlijsten als de Godot-versie
 * (maps/dagbesteding/dagbesteding_builder.gd), omgerekend naar Unreal:
 *   Unreal X = plattegrond x (west -> oost),  Y = plattegrond z (noord -> zuid),
 *   Z = omhoog, alles in cm, midden van het gebouw op (0,0,0).
 *
 * Fase 1 = "greybox plus": muren, open uitgangen, vloeren per kamer, plafond,
 * warme lampen, toog, dekking, ronde erker en buitenterrein met hek. Echte meubels/texturen komen later (Fab/Quixel).
 * Wordt op server EN clients lokaal gebouwd (niet gerepliceerd).
 */
UCLASS()
class FRONTLINEFORGE_API AFFMapBuilder : public AActor
{
	GENERATED_BODY()

public:
	AFFMapBuilder();
	virtual void BeginPlay() override;

	/** Spawnplekken (wereldcoordinaten, voeten) per team 1/2. */
	UFUNCTION(BlueprintCallable, Category = "Frontline Forge")
	static TArray<FTransform> GetSpawns(uint8 Team);
	/** Beginpunt voor toeschouwers. */
	UFUNCTION(BlueprintCallable, Category = "Frontline Forge")
	static FTransform GetSpectatorStart();

	/** Bouwt de map nu (ook in de editor, voor Scripts/bake_map.py). Tweede keer doet niets. */
	UFUNCTION(BlueprintCallable, CallInEditor, Category = "Frontline Forge")
	void BuildNow();

	/** PlayerStarts in het level met deze Player Start Tag: "Team1", "Team2" of "Spectator". */
	static TArray<class APlayerStart*> FindStarts(const UWorld* World, FName StartTag);
	/** true als het level zelf de map bevat (Content/Maps/Dagbesteding), dus niet in code bouwen. */
	static bool HasBakedMap(const UWorld* World);

	/** Laag/Midden/Hoog: lampschaduw en zonschaduw aan/uit. */
	void ApplyQuality(int32 Level);

private:
	bool bBuilt = false;
	void Build();
	/** Doos in plattegrond-meters: x0..x1, z0..z1 (grondvlak), y0..y1 (hoogte). */
	void Box(float X0, float Z0, float X1, float Z1, float Y0, float Y1, FName Mat, bool bCollision = true);
	void Cylinder(float X, float Z, float Radius, float Y0, float Y1, FName Mat, bool bCollision = true);
	void Lamp(float X, float Z, float Intensity = 2200.f);
	void Sphere(float X, float Z, float Y, float SX, float SY, float SZ, FName Mat, bool bCollision = true);
	void RotBox(float CX, float CZ, float YawDeg, float SizeX, float SizeZ, float Y0, float Y1, FName Mat, bool bCollision = true);
	void BuildRoundCorner();
	void BuildOutside();
	void WallRun(bool bHorizontal, float A0, float A1, float B0, float B1, const TArray<FVector2f>& Doors, int32 Outside);
	UMaterialInterface* Mat(FName Name);
	class UInstancedStaticMeshComponent* GetIsm(UStaticMesh* Mesh, UMaterialInterface* M, const FString& Key, bool bCollision);

	UPROPERTY() TObjectPtr<UStaticMesh> CubeMesh;
	UPROPERTY() TObjectPtr<UStaticMesh> CylMesh;
	UPROPERTY() TObjectPtr<UStaticMesh> SphereMesh;
	UPROPERTY() TObjectPtr<UMaterialInterface> BaseMat;
	UPROPERTY() TMap<FName, TObjectPtr<UMaterialInstanceDynamic>> Mats;
	UPROPERTY() TArray<TObjectPtr<UPointLightComponent>> Lights;
	UPROPERTY() TMap<FString, TObjectPtr<class UInstancedStaticMeshComponent>> Ism;
	UPROPERTY() TObjectPtr<class UDirectionalLightComponent> Sun;
};
