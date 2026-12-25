#include "FFOverdriveFx.h"
#include "FFArena.h"
#include "FFCharacter.h"
#include "FFGameInstance.h"
#include "FFGoalState.h"
#include "FFMovement.h"
#include "FFOverdriveState.h"
#include "Components/AudioComponent.h"
#include "Components/PointLightComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/Texture2D.h"
#include "Engine/World.h"
#include "GameFramework/PlayerController.h"
#include "Kismet/GameplayStatics.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "Misc/Paths.h"
#include "Sound/SoundAttenuation.h"
#include "Sound/SoundWaveProcedural.h"
#include "UObject/ConstructorHelpers.h"
#include "UnrealClient.h"

static constexpr int32 OdPuffCount = 90;
static constexpr int32 OdSampleRate = 22050;

AFFOverdriveFx::AFFOverdriveFx()
{
	PrimaryActorTick.bCanEverTick = true;
	bReplicates = false;
	RootComponent = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cube(TEXT("/Engine/BasicShapes/Cube.Cube"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cyl(TEXT("/Engine/BasicShapes/Cylinder.Cylinder"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Sph(TEXT("/Engine/BasicShapes/Sphere.Sphere"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cone(TEXT("/Engine/BasicShapes/Cone.Cone"));
	static ConstructorHelpers::FObjectFinder<UMaterialInterface> Solid(TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
	// Onbelichte materialen die met elke Unreal-installatie meekomen (kleur en doorzichtigheid instelbaar)
	static ConstructorHelpers::FObjectFinder<UMaterialInterface> Opaque(TEXT("/Engine/EngineMaterials/Widget3DPassThrough_Opaque_OneSided.Widget3DPassThrough_Opaque_OneSided"));
	static ConstructorHelpers::FObjectFinder<UMaterialInterface> Trans(TEXT("/Engine/EngineMaterials/Widget3DPassThrough_Translucent_OneSided.Widget3DPassThrough_Translucent_OneSided"));
	static ConstructorHelpers::FObjectFinder<UTexture2D> Tex(TEXT("/Engine/EngineResources/WhiteSquareTexture.WhiteSquareTexture"));
	Shapes = { Cube.Object, Cyl.Object, Sph.Object, Cone.Object };
	SolidBase = Solid.Object;
	GlowBase = Opaque.Object;
	HazeBase = Trans.Object;
	White = Tex.Object;

	BoomLight = CreateDefaultSubobject<UPointLightComponent>(TEXT("BoomLight"));
	BoomLight->SetupAttachment(RootComponent);
	BoomLight->SetLightColor(FLinearColor(1.f, 0.55f, 0.2f));
	BoomLight->SetAttenuationRadius(800.f);
	BoomLight->SetCastShadows(false);
	BoomLight->SetIntensity(0.f);
}

AFFOverdriveFx* AFFOverdriveFx::Get(const UWorld* World)
{
	if (!World) return nullptr;
	if (const AFFOverdriveState* GS = World->GetGameState<AFFOverdriveState>()) return GS->Fx.Get();
	const AFFGoalState* Goals = World->GetGameState<AFFGoalState>();
	return Goals ? Goals->Fx.Get() : nullptr;
}

void AFFOverdriveFx::BeginPlay()
{
	Super::BeginPlay();
	Falloff = NewObject<USoundAttenuation>(this);
	Falloff->Attenuation.bAttenuate = true;
	Falloff->Attenuation.bSpatialize = true;
	Falloff->Attenuation.AttenuationShapeExtents = FVector(500.f, 0.f, 0.f);
	Falloff->Attenuation.FalloffDistance = 6000.f;
	MakeSounds();

	Puffs.SetNum(OdPuffCount);
	for (int32 i = 0; i < OdPuffCount; i++)
	{
		FFODPart P;
		P.Shape = 2;
		UMaterialInstanceDynamic* M = UMaterialInstanceDynamic::Create(HazeBase, this);
		M->SetTextureParameterValue(TEXT("SlateUI"), White);
		UStaticMeshComponent* C = MakePart(this, RootComponent, P, M);
		C->SetUsingAbsoluteLocation(true);
		C->SetUsingAbsoluteRotation(true);
		C->SetUsingAbsoluteScale(true);
		C->SetVisibility(false);
		PuffParts.Add(C);
		PuffMats.Add(M);
	}
	TestStart = GetWorld()->GetRealTimeSeconds();
	NextShot = TestStart + 8.0;
}

// ------------------------------------------------------------------ bouwstenen

UMaterialInterface* AFFOverdriveFx::Glow(const FLinearColor& Color, float Alpha)
{
	const FString Key = FString::Printf(TEXT("g%s%.2f"), *Color.ToFColor(false).ToHex(), Alpha);
	if (const TObjectPtr<UMaterialInstanceDynamic>* Found = Mats.Find(Key)) return *Found;
	UMaterialInstanceDynamic* M = UMaterialInstanceDynamic::Create(Alpha < 1.f ? HazeBase : GlowBase, this);
	M->SetTextureParameterValue(TEXT("SlateUI"), White);
	M->SetVectorParameterValue(TEXT("TintColorAndOpacity"), Color.CopyWithNewOpacity(Alpha));
	Mats.Add(Key, M);
	return M;
}

UMaterialInterface* AFFOverdriveFx::PartMaterial(FName Name, const FLinearColor& ItemColor)
{
	if (Name == "glow") return Glow(ItemColor, 1.f);
	if (Name == "haze") return Glow(ItemColor, 0.22f);
	FLinearColor C = ItemColor * 0.7f;
	if (Name == "dark") C = FLinearColor(0.015f, 0.015f, 0.018f);
	else if (Name == "white") C = FLinearColor(0.8f, 0.8f, 0.77f);
	else if (Name == "gun_metal") C = FLinearColor(0.06f, 0.06f, 0.065f);
	else if (Name == "gun_poly") C = FLinearColor(0.09f, 0.1f, 0.07f);
	else if (Name == "gun_wood") C = FLinearColor(0.2f, 0.09f, 0.035f);
	else if (Name == "gun_red") C = FLinearColor(0.6f, 0.04f, 0.02f);
	return Solid(C);
}

UMaterialInterface* AFFOverdriveFx::Solid(const FLinearColor& C)
{
	const FString Key = TEXT("s") + C.ToFColor(false).ToHex();
	if (const TObjectPtr<UMaterialInstanceDynamic>* Found = Mats.Find(Key)) return *Found;
	UMaterialInstanceDynamic* M = UMaterialInstanceDynamic::Create(SolidBase, this);
	M->SetVectorParameterValue(TEXT("Color"), C);
	Mats.Add(Key, M);
	return M;
}

UStaticMeshComponent* AFFOverdriveFx::MakePart(AActor* InOwner, USceneComponent* Parent, const FFODPart& P, UMaterialInterface* M)
{
	UStaticMeshComponent* C = NewObject<UStaticMeshComponent>(InOwner);
	C->SetStaticMesh(Shapes[FMath::Clamp<int32>(P.Shape, 0, Shapes.Num() - 1)]);
	C->SetMaterial(0, M);
	C->SetupAttachment(Parent);
	C->SetRelativeLocationAndRotation(P.Loc, P.Rot);
	C->SetRelativeScale3D(P.Size / 100.0);         // basisvormen zijn 100 cm
	C->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	C->SetGenerateOverlapEvents(false);
	C->SetCastShadow(false);
	C->RegisterComponent();
	return C;
}

// ------------------------------------------------------------------ effecten

int32 AFFOverdriveFx::TakePuff()
{
	NextPuff = (NextPuff + 1) % FMath::Max(1, Puffs.Num());
	return NextPuff;
}

void AFFOverdriveFx::Puff(const FVector& At, float Size, float Time, const FLinearColor& Color, float Grow)
{
	if (Puffs.Num() == 0) return;
	const int32 i = TakePuff();
	FPuff& P = Puffs[i];
	P.T = 0.f; P.Life = Time; P.Size = Size * 2.f; P.Grow = Grow; P.Color = Color; P.bStreak = false;
	UStaticMeshComponent* C = PuffParts[i];
	C->SetStaticMesh(Shapes[2]);
	C->SetWorldLocationAndRotation(At, FRotator::ZeroRotator);
	C->SetWorldScale3D(FVector(P.Size / 100.f));
	PuffMats[i]->SetVectorParameterValue(TEXT("TintColorAndOpacity"), Color);
	C->SetVisibility(true);
}

void AFFOverdriveFx::Tracer(const FVector& From, const FVector& To)
{
	const FVector D = To - From;
	const double Len = D.Size();
	if (Puffs.Num() == 0 || Len < 150.0) return;
	const int32 i = TakePuff();
	FPuff& P = Puffs[i];
	P.T = 0.f; P.Life = 0.07f; P.Color = FLinearColor(1.f, 0.75f, 0.35f, 0.7f); P.bStreak = true;
	const double Shown = FMath::Min(Len * 0.7, 2500.0);
	UStaticMeshComponent* C = PuffParts[i];
	C->SetStaticMesh(Shapes[0]);
	C->SetWorldLocationAndRotation(From + D / Len * (Len * 0.15 + Shown * 0.5), D.Rotation());
	C->SetWorldScale3D(FVector(Shown / 100.0, 0.014, 0.014));
	PuffMats[i]->SetVectorParameterValue(TEXT("TintColorAndOpacity"), P.Color);
	C->SetVisibility(true);
}

void AFFOverdriveFx::Boom(const FVector& At)
{
	Puff(At, 50.f, 0.28f, FLinearColor(1.f, 0.55f, 0.1f, 0.9f), 4.2f);
	Puff(At, 35.f, 0.4f, FLinearColor(1.f, 0.16f, 0.02f, 0.7f), 5.5f);
	for (int32 i = 0; i < 5; i++)
	{
		const FVector Off(FMath::FRandRange(-80.f, 80.f), FMath::FRandRange(-80.f, 80.f), FMath::FRandRange(0.f, 95.f));
		Puff(At + Off, 30.f, FMath::FRandRange(0.6f, 1.f), FLinearColor(0.08f, 0.075f, 0.07f, 0.5f), 3.f);
	}
	BoomLight->SetWorldLocation(At + FVector(0, 0, 20));
	BoomLight->SetIntensity(40000.f);
	Sound("boom", At);
#if !UE_BUILD_SHIPPING
	// Test: ook een beeld van ontploffingen die in beeld zijn
	const APlayerController* PC = GetWorld()->GetFirstPlayerController();
	FVector Eye; FRotator View;
	if (PC && BoomShots < 6 && BoomShotAt <= 0.0)
	{
		PC->GetPlayerViewPoint(Eye, View);
		FCollisionQueryParams Q(SCENE_QUERY_STAT(FFBoomShot), false, PC->GetPawn());
		const FVector To = At + FVector(0, 0, 20) - Eye;
		if (To.Size() < 3000.0 && (To.GetSafeNormal() | View.Vector()) > 0.8 && !GetWorld()->LineTraceTestByChannel(Eye, Eye + To * 0.95, ECC_Pawn, Q)) BoomShotAt = GetWorld()->GetRealTimeSeconds() + 0.08;
	}
#endif
}

void AFFOverdriveFx::Tick(float Dt)
{
	Super::Tick(Dt);
	for (int32 i = 0; i < Puffs.Num(); i++)
	{
		FPuff& P = Puffs[i];
		if (P.Life <= 0.f) continue;
		P.T += Dt;
		const float K = P.T / P.Life;
		if (K >= 1.f)
		{
			P.Life = 0.f;
			PuffParts[i]->SetVisibility(false);
			continue;
		}
		if (!P.bStreak) PuffParts[i]->SetWorldScale3D(FVector(P.Size / 100.f * FMath::Lerp(1.f, P.Grow, 1.f - FMath::Square(1.f - K))));
		PuffMats[i]->SetVectorParameterValue(TEXT("TintColorAndOpacity"), P.Color.CopyWithNewOpacity(P.Color.A * (1.f - K)));
	}
	if (BoomLight->Intensity > 0.f) BoomLight->SetIntensity(FMath::Max(0.f, BoomLight->Intensity - Dt * 130000.f));

	const double Now = GetWorld()->GetRealTimeSeconds();
	for (int32 i = Playing.Num() - 1; i >= 0; i--)
	{
		if (Now < Playing[i].Key) continue;
		if (UAudioComponent* A = Playing[i].Value.Get()) A->Stop();
		Playing.RemoveAt(i);
	}
#if !UE_BUILD_SHIPPING
	static const bool bTest = FParse::Param(FCommandLine::Get(), TEXT("odtest"));
	if (bTest) RunTest(Dt);
#endif
}

/** -odtest [-odseconds=60]: elke 8 s een beeld in Saved/Screenshots en de fps in het logboek, daarna stoppen. */
void AFFOverdriveFx::RunTest(float Dt)
{
	const double Now = GetWorld()->GetRealTimeSeconds();
	TestFrames++;
	// Als client stuurt er geen bot: zelf rennen, draaien, springen en schieten (test van de netwerkbeweging)
	APlayerController* PC = GetNetMode() == NM_Client ? GetWorld()->GetFirstPlayerController() : nullptr;
	AFFCharacter* C = PC ? Cast<AFFCharacter>(PC->GetPawn()) : nullptr;
	if (C && !C->bDead)
	{
		const double T = FMath::Fmod(Now - TestStart, 6.0);
		PC->SetControlRotation(FRotator(0.0, PC->GetControlRotation().Yaw + 50.0 * Dt, 0.0));
		C->AddMovementInput(FRotator(0.0, PC->GetControlRotation().Yaw, 0.0).Vector());
		if (UFFMovement* M = Cast<UFFMovement>(C->GetCharacterMovement())) M->bHoldJump = T > 3.0 && T < 4.5;
		if (T < 2.0 && C->Arena->IsOn()) C->Arena->TryFire();
	}
	if (BoomShotAt > 0.0 && Now >= BoomShotAt)
	{
		BoomShotAt = 0.0;
		FScreenshotRequest::RequestScreenshot(FPaths::ProjectSavedDir() / FString::Printf(TEXT("Screenshots/overdrive-knal-%02d.png"), ++BoomShots), true, false);
		return;
	}
	if (Now < NextShot) return;
	UE_LOG(LogTemp, Display, TEXT("[Test] %.0f s, %.0f fps gemiddeld"), Now - TestStart, TestFrames / 8.0);
	TestFrames = 0;
	NextShot = Now + 8.0;
	FScreenshotRequest::RequestScreenshot(FPaths::ProjectSavedDir() / FString::Printf(TEXT("Screenshots/overdrive-%02d.png"), ++ShotIndex), true, false);
	float Seconds = 60.f;
	FParse::Value(FCommandLine::Get(), TEXT("odseconds="), Seconds);
	if (Now - TestStart > Seconds) FPlatformMisc::RequestExit(false);
}

// ------------------------------------------------------------------ geluid

static void OdPcm(const TArray<float>& S, TArray<uint8>& Out)
{
	Out.SetNumUninitialized(S.Num() * 2);
	int16* D = reinterpret_cast<int16*>(Out.GetData());
	for (int32 i = 0; i < S.Num(); i++) D[i] = static_cast<int16>(FMath::Clamp(S[i], -1.f, 1.f) * 30000.f);
}

/** Knal: ruis met een lage dreun eronder. */
static TArray<uint8> OdNoise(float Dur, float Bright, float Thump, float Decay)
{
	const int32 N = int32(OdSampleRate * Dur);
	TArray<float> S;
	S.SetNumUninitialized(N);
	FRandomStream R(int32(Thump * 100.f));
	float Lp = 0.f;
	for (int32 i = 0; i < N; i++)
	{
		const float T = float(i) / N;
		Lp = FMath::Lerp(Lp, R.FRandRange(-1.f, 1.f), Bright);
		S[i] = (Lp * (0.6f + 0.16f / Bright) + FMath::Sin(2.f * PI * Thump * i / OdSampleRate * (1.f - T * 0.4f)) * 0.7f) * FMath::Exp(-T * Decay) * FMath::Min(1.f, i / 40.f);
	}
	TArray<uint8> Out;
	OdPcm(S, Out);
	return Out;
}

/** Kort melodietje. */
static TArray<uint8> OdTones(std::initializer_list<float> Freqs, float Each)
{
	const int32 Len = int32(OdSampleRate * Each);
	TArray<float> S;
	S.SetNumZeroed(Len * (int32(Freqs.size()) + 2));
	int32 K = 0;
	for (const float F : Freqs)
	{
		for (int32 i = 0; i < Len * 3 && K * Len + i < S.Num(); i++)
		{
			const float Ph = 2.f * PI * F * i / OdSampleRate;
			S[K * Len + i] += (FMath::Sin(Ph) + 0.3f * FMath::Sin(Ph * 2.f)) * FMath::Exp(-3.5f * i / Len) * FMath::Min(1.f, i / 60.f) * 0.4f;
		}
		K++;
	}
	TArray<uint8> Out;
	OdPcm(S, Out);
	return Out;
}

/** Roep om hulp: twee lettergrepen met de boventonen van een stem. */
static TArray<uint8> OdHelp(float Pitch)
{
	TArray<float> S;
	S.SetNumUninitialized(int32(OdSampleRate * 0.95f));
	for (int32 i = 0; i < S.Num(); i++)
	{
		const float T = float(i) / OdSampleRate;
		const bool bFirst = T < 0.42f;
		const float U = bFirst ? T / 0.42f : (T - 0.42f) / 0.53f;
		const float Env = FMath::Clamp(U * 12.f, 0.f, 1.f) * FMath::Clamp((1.f - U) * 5.f, 0.f, 1.f);
		const float Hz = Pitch * (bFirst ? 1.1f + 0.15f * U : 1.3f - 0.35f * U);
		float V = 0.f;
		for (int32 k = 1; k < 8; k++)
		{
			const float F = Hz * k;
			V += FMath::Sin(2.f * PI * F * T) * (FMath::Exp(-FMath::Square((F - 700.f) / 260.f)) + 0.6f * FMath::Exp(-FMath::Square((F - 1200.f) / 300.f)) + 0.25f / k);
		}
		S[i] = V * 0.28f * Env;
	}
	TArray<uint8> Out;
	OdPcm(S, Out);
	return Out;
}

void AFFOverdriveFx::MakeSounds()
{
	Pcm.Add("pistol", OdNoise(0.18f, 0.55f, 150.f, 8.f));
	Pcm.Add("smg", OdNoise(0.12f, 0.6f, 190.f, 8.f));
	Pcm.Add("rifle", OdNoise(0.2f, 0.5f, 120.f, 8.f));
	Pcm.Add("shotgun", OdNoise(0.35f, 0.4f, 60.f, 6.f));
	Pcm.Add("rocket", OdNoise(0.4f, 0.18f, 95.f, 5.f));
	Pcm.Add("sniper", OdNoise(0.5f, 0.45f, 75.f, 6.f));
	Pcm.Add("boom", OdNoise(0.9f, 0.12f, 42.f, 4.5f));
	Pcm.Add("empty", OdNoise(0.04f, 0.8f, 300.f, 9.f));
	Pcm.Add("switch", OdNoise(0.07f, 0.5f, 180.f, 8.f));
	Pcm.Add("pickup", OdTones({ 520.f, 780.f }, 0.06f));
	Pcm.Add("mega", OdTones({ 330.f, 495.f, 660.f, 990.f }, 0.08f));
	Pcm.Add("power", OdTones({ 220.f, 330.f, 440.f, 660.f, 880.f }, 0.08f));
	Pcm.Add("power_up", OdTones({ 660.f, 440.f, 660.f }, 0.12f));
	Pcm.Add("frag", OdTones({ 880.f }, 0.09f));
	Pcm.Add("medal", OdTones({ 660.f, 880.f, 1320.f }, 0.09f));
	Pcm.Add("lead", OdTones({ 440.f, 587.f, 880.f }, 0.12f));
	Pcm.Add("behind", OdTones({ 440.f, 330.f }, 0.14f));
	Pcm.Add("info", OdTones({ 660.f, 440.f }, 0.11f));
	Pcm.Add("help_a", OdHelp(175.f));
	Pcm.Add("help_b", OdHelp(235.f));
	Pcm.Add("help_c", OdHelp(130.f));
}

void AFFOverdriveFx::Play(FName Id, const FVector* At)
{
	const TArray<uint8>* Data = Pcm.Find(Id);
	if (!Data || Playing.Num() >= 20) return;
	if (At)
	{
		const APlayerController* PC = GetWorld()->GetFirstPlayerController();
		FVector Ear; FRotator Rot;
		if (PC) { PC->GetPlayerViewPoint(Ear, Rot); if (FVector::DistSquared(Ear, *At) > FMath::Square(6500.0)) return; }
	}
	const UFFGameInstance* GI = GetGameInstance<UFFGameInstance>();
	const float Volume = GI && GI->Profile() ? GI->Profile()->Volume : 0.8f;
	const float Seconds = Data->Num() / 2.f / OdSampleRate;
	USoundWaveProcedural* W = NewObject<USoundWaveProcedural>(this);
	W->SetSampleRate(OdSampleRate);
	W->NumChannels = 1;
	W->Duration = Seconds;
	W->bLooping = false;
	W->SoundGroup = SOUNDGROUP_Effects;
	W->QueueAudio(Data->GetData(), Data->Num());
	UAudioComponent* A = At ? UGameplayStatics::SpawnSoundAtLocation(this, W, *At, FRotator::ZeroRotator, Volume, FMath::FRandRange(0.94f, 1.06f), 0.f, Falloff)
		: UGameplayStatics::SpawnSound2D(this, W, Volume * 0.6f);
	if (A) Playing.Emplace(GetWorld()->GetRealTimeSeconds() + Seconds + 0.1, A);
}
