#include "FFMapBuilder.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/PointLightComponent.h"
#include "Components/DirectionalLightComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/PostProcessVolume.h"
#include "Engine/StaticMesh.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "UObject/ConstructorHelpers.h"
#include "Engine/World.h"

// Plattegrond-midden (zelfde als Godot OX/OZ).
static constexpr float OX = 25.8f;
static constexpr float OZ = 10.42f;
static constexpr float WALL_H = 3.0f;    // GOK: plafondhoogte staat niet op de tekening
static constexpr float PARAPET_H = 3.5f;
static constexpr float DOOR_H = 2.15f;
static constexpr float DOOR_W = 1.2f;    // GOK: 1,2 m (tekening ~0,9 m) voor doorloop

struct FWallDef { float A0, A1, B0, B1; TArray<FVector2f> Doors; int32 Outside; };
struct FRoomDef { float X0, Z0, X1, Z1; const TCHAR* Floor; TArray<FVector2f> Lamps; };

// Deur = (midden, breedte; 0 = standaard). Zie dagbesteding_builder.gd.
static const TArray<FWallDef>& WallsH()
{
	static const TArray<FWallDef> W = {
		{0.0f, 0.32f, 0.0f, 47.59f, {}, -1},
		{8.40f, 8.60f, 0.32f, 47.39f, {{1.8f,0},{5.0f,0},{8.2f,0},{16.9f,0},{20.2f,0},{25.6f,0},{29.6f,0},{33.6f,0},{37.6f,0},{41.3f,0},{45.4f,0}}, 0},
		{11.30f, 11.40f, 0.32f, 6.25f, {{3.2f,0}}, 0},
		{13.85f, 13.95f, 0.32f, 6.25f, {{4.6f,0}}, 0},
		{16.87f, 16.97f, 0.32f, 6.25f, {{4.6f,0}}, 0},
		{12.30f, 12.50f, 6.25f, 27.09f, {{7.6f,0},{13.2f,0},{16.6f,0},{19.9f,0},{24.2f,0}}, 0},
		{20.52f, 20.84f, 0.0f, 27.09f, {}, 1},
		{16.35f, 16.45f, 27.09f, 30.85f, {{28.97f,2.0f}}, 0},
		{18.90f, 19.22f, 26.75f, 34.95f, {}, 1},
		{10.40f, 10.60f, 30.85f, 34.61f, {{32.0f,0}}, 0},
		{10.40f, 10.60f, 34.61f, 47.39f, {{36.4f,1.6f},{40.2f,1.6f}}, 0},
		{10.40f, 10.60f, 47.39f, 51.60f, {}, -1},
		{20.40f, 20.72f, 41.10f, 51.60f, {}, 1},
		{12.80f, 12.90f, 47.59f, 51.28f, {{50.2f,1.0f}}, 0},
		{2.80f, 2.90f, 43.49f, 47.39f, {{44.6f,1.0f}}, 0},
		{3.30f, 3.40f, 24.40f, 26.75f, {{25.5f,0.9f}}, 0},
	};
	return W;
}

static const TArray<FWallDef>& WallsV()
{
	static const TArray<FWallDef> W = {
		{0.0f, 0.32f, 0.0f, 20.84f, {}, -1},
		{6.25f, 6.59f, 0.32f, 8.40f, {}, 0},
		{18.55f, 18.89f, 0.32f, 8.40f, {}, 0},
		{26.75f, 27.09f, 0.32f, 8.40f, {}, 0},
		{30.85f, 31.19f, 0.32f, 8.40f, {}, 0},
		{39.05f, 39.39f, 0.32f, 8.40f, {}, 0},
		{43.15f, 43.49f, 0.32f, 8.40f, {}, 0},
		{47.39f, 47.59f, 0.0f, 10.40f, {}, 1},
		{24.30f, 24.40f, 0.32f, 3.40f, {}, 0},
		{6.25f, 6.59f, 11.30f, 20.52f, {{19.1f,0}}, 0},
		{14.57f, 14.67f, 12.50f, 20.52f, {{16.6f,0}}, 0},   // GOK: extra deur zaal 8 <-> kamer 9
		{18.55f, 18.89f, 12.50f, 20.52f, {}, 0},
		{22.65f, 22.99f, 12.50f, 20.52f, {}, 0},
		{26.75f, 27.09f, 12.30f, 18.90f, {{13.9f,0}}, 0},
		{26.75f, 27.09f, 18.90f, 20.84f, {}, 1},
		{15.95f, 16.05f, 8.60f, 12.30f, {{10.45f,1.8f}}, 0},  // tussendeuren gang
		{18.67f, 18.77f, 8.60f, 12.30f, {{10.45f,1.8f}}, 0},
		{30.85f, 31.19f, 10.60f, 18.90f, {{13.0f,0}}, 0},
		{34.61f, 34.95f, 10.40f, 19.22f, {}, 0},
		{34.61f, 34.95f, 19.22f, 20.40f, {}, -1},
		{51.28f, 51.60f, 10.40f, 20.72f, {}, 1},
		{47.39f, 47.59f, 10.60f, 12.80f, {}, 0},
	};
	return W;
}

static const TArray<FRoomDef>& Rooms()
{
	static const TArray<FRoomDef> R = {
		{0.0f, 0.0f, 6.42f, 8.50f, TEXT("vinyl"), {{3.3f,4.4f}}},                      // kamer 1 (spawn Team 1)
		{6.42f, 0.0f, 18.72f, 8.50f, TEXT("vinyl"), {{9.6f,4.4f},{15.5f,4.4f}}},       // grote zaal
		{18.72f, 0.0f, 26.92f, 8.50f, TEXT("vinyl"), {{21.6f,5.2f}}},                  // kamer 3
		{26.92f, 0.0f, 31.02f, 8.50f, TEXT("carpet"), {{29.0f,4.2f}}},                 // kamer 4
		{31.02f, 0.0f, 39.22f, 8.50f, TEXT("carpet"), {{33.2f,4.2f},{37.0f,4.2f}}},    // kantoor
		{39.22f, 0.0f, 43.32f, 8.50f, TEXT("carpet"), {{41.3f,4.2f}}},                 // vergaderkamer
		{43.32f, 0.0f, 47.59f, 8.50f, TEXT("vinyl"), {{45.4f,5.6f}}},                  // kamer 7
		{0.0f, 8.50f, 6.59f, 11.35f, TEXT("tiles"), {{3.2f,9.9f}}},                    // gang west
		{6.59f, 8.50f, 30.85f, 12.40f, TEXT("tiles"), {{10.6f,10.4f},{17.3f,10.4f},{23.5f,10.4f},{29.0f,11.6f}}},
		{30.85f, 8.50f, 47.59f, 10.50f, TEXT("tiles"), {{35.0f,9.5f},{42.0f,9.5f}}},
		{0.0f, 11.35f, 6.59f, 13.90f, TEXT("vinyl"), {{3.3f,12.6f}}},
		{0.0f, 13.90f, 6.59f, 16.92f, TEXT("carpet"), {{3.3f,15.4f}}},
		{0.0f, 16.92f, 6.59f, 20.84f, TEXT("vinyl"), {{3.3f,18.7f}}},
		{6.59f, 12.40f, 14.62f, 20.84f, TEXT("vinyl"), {{8.8f,16.5f},{12.4f,16.5f}}},  // zaal 8
		{14.62f, 12.40f, 18.72f, 20.84f, TEXT("carpet"), {{16.6f,16.5f}}},             // kamer 9
		{18.72f, 12.40f, 22.82f, 20.84f, TEXT("carpet"), {{20.8f,16.5f}}},             // kamer 10
		{22.82f, 12.40f, 27.09f, 20.84f, TEXT("vinyl"), {{24.9f,16.0f}}},              // kamer 11
		{27.09f, 12.40f, 30.85f, 19.22f, TEXT("tiles"), {{29.0f,15.8f}}},              // sas
		{30.85f, 10.50f, 34.78f, 19.22f, TEXT("toilet"), {{32.0f,12.6f},{32.0f,16.8f}}},
		{34.78f, 10.50f, 51.60f, 20.72f, TEXT("planks"), {{38.0f,13.6f},{42.6f,13.0f},{42.8f,18.3f},{47.2f,18.6f},{50.2f,16.4f},{49.4f,11.8f}}}, // bar
	};
	return R;
}

static const float RoofRects[][4] = {
	{0.0f, 0.0f, 47.59f, 12.40f},
	{0.0f, 12.30f, 27.09f, 20.84f},
	{27.09f, 10.40f, 34.95f, 19.22f},
	{34.61f, 10.40f, 51.60f, 20.72f},
};

static FVector W(float X, float Z, float Y) { return FVector((X - OX) * 100.f, (Z - OZ) * 100.f, Y * 100.f); }

AFFMapBuilder::AFFMapBuilder()
{
	PrimaryActorTick.bCanEverTick = false;
	bReplicates = false;
	RootComponent = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
	RootComponent->SetMobility(EComponentMobility::Static);

	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cube(TEXT("/Engine/BasicShapes/Cube.Cube"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cyl(TEXT("/Engine/BasicShapes/Cylinder.Cylinder"));
	static ConstructorHelpers::FObjectFinder<UMaterialInterface> M(TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
	CubeMesh = Cube.Object;
	CylMesh = Cyl.Object;
	BaseMat = M.Object;
}

void AFFMapBuilder::BeginPlay()
{
	Super::BeginPlay();
	Build();
}

UMaterialInterface* AFFMapBuilder::Mat(FName Name)
{
	if (TObjectPtr<UMaterialInstanceDynamic>* Found = Mats.Find(Name)) return *Found;
	// Kleuren (lineair). GOK: echte texturen volgen in fase 2.
	static const TMap<FName, FLinearColor> Colors = {
		{"vinyl", FLinearColor(0.34f, 0.31f, 0.27f)},
		{"carpet", FLinearColor(0.07f, 0.08f, 0.10f)},
		{"tiles", FLinearColor(0.28f, 0.28f, 0.27f)},
		{"toilet", FLinearColor(0.55f, 0.56f, 0.56f)},
		{"planks", FLinearColor(0.20f, 0.11f, 0.05f)},
		{"wall", FLinearColor(0.62f, 0.58f, 0.52f)},
		{"wall_out", FLinearColor(0.30f, 0.12f, 0.07f)},  // baksteen
		{"ceiling", FLinearColor(0.70f, 0.70f, 0.68f)},
		{"frame", FLinearColor(0.12f, 0.08f, 0.05f)},
		{"wood_dark", FLinearColor(0.07f, 0.035f, 0.02f)},
		{"granite", FLinearColor(0.03f, 0.03f, 0.03f)},
		{"steel", FLinearColor(0.35f, 0.36f, 0.38f)},
		{"crate", FLinearColor(0.12f, 0.13f, 0.06f)},
		{"grass", FLinearColor(0.05f, 0.10f, 0.03f)},
		{"skirting", FLinearColor(0.05f, 0.05f, 0.05f)},
		{"lamp", FLinearColor(1.0f, 0.9f, 0.7f)},
	};
	UMaterialInstanceDynamic* MID = UMaterialInstanceDynamic::Create(BaseMat, this);
	const FLinearColor* C = Colors.Find(Name);
	MID->SetVectorParameterValue(TEXT("Color"), C ? *C : FLinearColor(0.5f, 0.5f, 0.5f));
	Mats.Add(Name, MID);
	return MID;
}

// Alle blokken worden per vorm+materiaal samengevoegd in een instanced mesh
// (1 draw call per materiaal) - belangrijk voor de UHD 630.
UInstancedStaticMeshComponent* AFFMapBuilder::GetIsm(UStaticMesh* Mesh, UMaterialInterface* M, const FString& Key, bool bCollision)
{
	AFFMapBuilder* Owner = this;
	if (TObjectPtr<UInstancedStaticMeshComponent>* F = Ism.Find(Key)) return *F;
	UInstancedStaticMeshComponent* C = NewObject<UInstancedStaticMeshComponent>(Owner, *FString::Printf(TEXT("ISM_%s"), *Key));
	C->SetMobility(EComponentMobility::Static);
	C->SetStaticMesh(Mesh);
	C->SetMaterial(0, M);
	C->SetCollisionEnabled(bCollision ? ECollisionEnabled::QueryAndPhysics : ECollisionEnabled::NoCollision);
	C->SetCollisionProfileName(bCollision ? TEXT("BlockAll") : TEXT("NoCollision"));
	C->SetupAttachment(Owner->GetRootComponent());
	C->RegisterComponent();
	Owner->AddInstanceComponent(C);
	Ism.Add(Key, C);
	return C;
}

void AFFMapBuilder::Box(float X0, float Z0, float X1, float Z1, float Y0, float Y1, FName MatName, bool bCollision)
{
	if (X1 - X0 <= 0.001f || Z1 - Z0 <= 0.001f || Y1 - Y0 <= 0.001f) return;
	const FString Key = FString::Printf(TEXT("box_%s_%d"), *MatName.ToString(), bCollision ? 1 : 0);
	UInstancedStaticMeshComponent* C = GetIsm(CubeMesh, Mat(MatName), Key, bCollision);
	const FVector Center = W((X0 + X1) * 0.5f, (Z0 + Z1) * 0.5f, (Y0 + Y1) * 0.5f);
	C->AddInstance(FTransform(FRotator::ZeroRotator, Center, FVector(X1 - X0, Z1 - Z0, Y1 - Y0)), true);
}

void AFFMapBuilder::Cylinder(float X, float Z, float Radius, float Y0, float Y1, FName MatName, bool bCollision)
{
	const FString Key = FString::Printf(TEXT("cyl_%s_%d"), *MatName.ToString(), bCollision ? 1 : 0);
	UInstancedStaticMeshComponent* C = GetIsm(CylMesh, Mat(MatName), Key, bCollision);
	C->AddInstance(FTransform(FRotator::ZeroRotator, W(X, Z, (Y0 + Y1) * 0.5f), FVector(Radius * 2.f, Radius * 2.f, Y1 - Y0)), true);
}

void AFFMapBuilder::Lamp(float X, float Z, float Intensity)
{
	// Plafondlamp: armatuur + puntlicht zonder schaduw (goedkoop).
	Box(X - 0.3f, Z - 0.3f, X + 0.3f, Z + 0.3f, WALL_H - 0.04f, WALL_H, "lamp", false);
	UPointLightComponent* L = NewObject<UPointLightComponent>(this);
	L->SetMobility(EComponentMobility::Movable);
	L->SetupAttachment(RootComponent);
	L->SetWorldLocation(W(X, Z, WALL_H - 0.25f));
	L->IntensityUnits = ELightUnits::Candelas;
	L->SetIntensity(Intensity / 25.f);               // GOK: ~90 cd per lamp
	L->SetLightColor(FLinearColor(1.0f, 0.80f, 0.58f));
	L->SetAttenuationRadius(850.f);
	L->SetCastShadows(false);
	L->RegisterComponent();
	AddInstanceComponent(L);
	Lights.Add(L);
}

void AFFMapBuilder::WallRun(bool bH, float A0, float A1, float B0, float B1, const TArray<FVector2f>& Doors, int32 Outside)
{
	const float H = Outside != 0 ? PARAPET_H : WALL_H;
	const FName M = Outside != 0 ? FName("wall_out") : FName("wall");
	auto Piece = [&](float b0, float b1, float y0, float y1, FName Mt)
	{
		if (bH) Box(b0, A0, b1, A1, y0, y1, Mt);
		else    Box(A0, b0, A1, b1, y0, y1, Mt);
	};
	TArray<FVector2f> Sorted = Doors;
	Sorted.Sort([](const FVector2f& L, const FVector2f& R) { return L.X < R.X; });
	float Cursor = B0;
	for (const FVector2f& D : Sorted)
	{
		const float Wd = D.Y > 0.f ? D.Y : DOOR_W;
		const float D0 = D.X - Wd * 0.5f, D1 = D.X + Wd * 0.5f;
		Piece(Cursor, D0, 0.f, H, M);
		Piece(D0, D1, DOOR_H, H, M);                         // bovendorpel
		// Kozijn (donker hout) aan beide kanten
		Piece(D0 - 0.06f, D0, 0.f, DOOR_H, "frame");
		Piece(D1, D1 + 0.06f, 0.f, DOOR_H, "frame");
		Cursor = D1;
	}
	Piece(Cursor, B1, 0.f, H, M);
	// Plint
	if (Outside == 0)
	{
		Cursor = B0;
		for (const FVector2f& D : Sorted)
		{
			const float Wd = D.Y > 0.f ? D.Y : DOOR_W;
			if (bH) { Box(Cursor, A0 - 0.01f, D.X - Wd * 0.5f, A1 + 0.01f, 0.f, 0.08f, "skirting", false); }
			else    { Box(A0 - 0.01f, Cursor, A1 + 0.01f, D.X - Wd * 0.5f, 0.f, 0.08f, "skirting", false); }
			Cursor = D.X + Wd * 0.5f;
		}
		if (bH) Box(Cursor, A0 - 0.01f, B1, A1 + 0.01f, 0.f, 0.08f, "skirting", false);
		else    Box(A0 - 0.01f, Cursor, A1 + 0.01f, B1, 0.f, 0.08f, "skirting", false);
	}
}

void AFFMapBuilder::Build()
{
	// Grond buiten + vloeren per kamer
	Box(-20.f, -20.f, 72.f, 41.f, -0.3f, -0.12f, "grass");
	for (const FRoomDef& R : Rooms())
	{
		Box(R.X0, R.Z0, R.X1, R.Z1, -0.12f, 0.f, FName(R.Floor));
		for (const FVector2f& L : R.Lamps) Lamp(L.X, L.Y);
	}
	// Muren
	for (const FWallDef& D : WallsH()) WallRun(true, D.A0, D.A1, D.B0, D.B1, D.Doors, D.Outside);
	for (const FWallDef& D : WallsV()) WallRun(false, D.A0, D.A1, D.B0, D.B1, D.Doors, D.Outside);
	// Gesloten buitendeuren (alleen beeld)
	Box(28.07f, 18.88f, 29.87f, 19.24f, 0.f, DOOR_H, "steel");
	Box(51.26f, 14.3f, 51.62f, 15.3f, 0.f, DOOR_H, "steel");
	// Plafond / dak
	for (const auto& R : RoofRects) Box(R[0], R[1], R[2], R[3], WALL_H, WALL_H + 0.25f, "ceiling");

	// ---- Bar: U-vormige toog (zelfde maten als Godot) ----
	const float Legs[][4] = { {45.27f, 12.40f, 45.75f, 16.70f}, {45.27f, 16.22f, 49.00f, 16.70f}, {48.52f, 14.60f, 49.00f, 16.70f} };
	for (const auto& L : Legs)
	{
		Box(L[0], L[1], L[2], L[3], 0.f, 1.04f, "wood_dark");
		Box(L[0] - 0.05f, L[1] - 0.05f, L[2] + 0.05f, L[3] + 0.05f, 1.04f, 1.1f, "granite");
	}
	for (float X : {45.9f, 46.6f, 47.3f, 48.0f, 48.7f}) Cylinder(X, 17.05f, 0.18f, 0.f, 0.75f, "steel");
	// Statafels (dekking) en fusten
	for (const FVector2f P : { FVector2f(37.2f, 13.0f), FVector2f(38.8f, 14.8f), FVector2f(37.0f, 16.6f) })
	{
		Cylinder(P.X, P.Y, 0.06f, 0.f, 1.05f, "steel");
		Cylinder(P.X, P.Y, 0.35f, 1.05f, 1.09f, "wood_dark");
	}
	for (const FVector2f P : { FVector2f(39.2f, 17.9f), FVector2f(39.7f, 17.9f), FVector2f(39.45f, 17.45f) }) Cylinder(P.X, P.Y, 0.23f, 0.f, 0.6f, "steel");
	// Banken langs de zuidmuur van de bar
	for (const FVector2f B : { FVector2f(41.4f, 43.1f), FVector2f(43.6f, 47.2f), FVector2f(47.7f, 51.28f) })
	{
		Box(B.X, 19.88f, B.Y, 20.40f, 0.f, 0.5f, "wood_dark");
		Box(B.X, 20.20f, B.Y, 20.40f, 0.5f, 1.0f, "wood_dark");
	}
	for (float X : {42.3f, 45.0f, 47.7f, 50.4f}) Box(X - 0.6f, 18.8f, X + 0.6f, 19.5f, 0.72f, 0.76f, "wood_dark");

	// ---- Dekking: kratten waar de Godot-map ze ook heeft ----
	auto Crate = [this](float X, float Z, float SX, float SY, float SZ) { Box(X - SX / 2, Z - SZ / 2, X + SX / 2, Z + SZ / 2, 0.f, SY, "crate"); };
	Crate(3.1f, 7.2f, 0.9f, 0.9f, 0.9f);
	Crate(4.4f, 19.4f, 1.0f, 1.0f, 1.0f);
	Crate(12.6f, 16.6f, 1.0f, 1.0f, 1.0f);
	Crate(39.5f, 18.75f, 0.9f, 0.7f, 0.6f);
	// Lockers in kamer 1 (spawn Team 1)
	Box(0.32f, 2.0f, 0.82f, 6.8f, 0.f, 1.9f, "steel");
	// Bureaus in het kantoor (GOK, tekening heeft geen meubels-details)
	for (float X : {32.4f, 34.4f, 36.4f}) for (float Z : {2.0f, 5.0f}) Box(X, Z, X + 1.6f, Z + 0.8f, 0.72f, 0.76f, "wood_dark");
	// Grote tafels in zaal 8 en de grote zaal
	for (const FVector2f T : { FVector2f(9.6f, 15.0f), FVector2f(9.6f, 18.0f), FVector2f(10.0f, 3.0f), FVector2f(14.0f, 5.5f) })
		Box(T.X - 1.0f, T.Y - 0.5f, T.X + 1.0f, T.Y + 0.5f, 0.72f, 0.77f, "wood_dark");
	// Toiletblok: hokjes
	for (float Z : {11.2f, 12.9f, 14.6f}) Box(32.80f, Z, 32.84f, Z + 1.3f, 0.15f, 2.1f, "steel");

	// ---- Licht: belichting (vast) + zon voor buiten ----
	Sun = NewObject<UDirectionalLightComponent>(this);
	Sun->SetMobility(EComponentMobility::Movable);
	Sun->SetupAttachment(RootComponent);
	Sun->SetWorldRotation(FRotator(-40.f, 35.f, 0.f));
	Sun->SetIntensity(6.f);
	Sun->SetLightColor(FLinearColor(1.f, 0.92f, 0.8f));
	Sun->SetCastShadows(false);
	Sun->RegisterComponent();
	AddInstanceComponent(Sun);

	// Belichting vastzetten zodat binnen en buiten niet steeds verspringt.
	FActorSpawnParameters P;
	P.Owner = this;
	if (APostProcessVolume* PPV = GetWorld()->SpawnActor<APostProcessVolume>(APostProcessVolume::StaticClass(), FTransform::Identity, P))
	{
		PPV->bUnbound = true;
		PPV->Settings.bOverride_AutoExposureMinBrightness = true;
		PPV->Settings.bOverride_AutoExposureMaxBrightness = true;
		PPV->Settings.AutoExposureMinBrightness = 1.0f;   // GOK: bijstellen na eerste test
		PPV->Settings.AutoExposureMaxBrightness = 4.0f;
		PPV->Settings.bOverride_VignetteIntensity = true;
		PPV->Settings.VignetteIntensity = 0.35f;
		PPV->Settings.bOverride_BloomIntensity = true;
		PPV->Settings.BloomIntensity = 0.4f;
	}

	ApplyQuality(1);
}

void AFFMapBuilder::ApplyQuality(int32 Level)
{
	// Laag: geen enkele schaduw. Midden: zon. Hoog: ook de lampen.
	if (Sun) Sun->SetCastShadows(Level >= 1);
	for (UPointLightComponent* L : Lights) if (L) L->SetCastShadows(Level >= 2);
}

TArray<FTransform> AFFMapBuilder::GetSpawns(uint8 Team)
{
	// Zelfde plekken als dagbesteding_world.tscn (12 per team, rooster).
	TArray<FTransform> Out;
	if (Team == 1)
	{
		for (float Z : {2.0f, 3.4f, 4.8f, 6.2f})
			for (float X : {1.5f, 3.2f, 4.9f})
				Out.Add(FTransform(FRotator(0.f, 90.f, 0.f), W(X, Z, 0.95f)));   // kijkt naar het zuiden (deuren)
	}
	else
	{
		for (float Z : {12.8f, 14.3f, 15.8f, 17.3f})
			for (float X : {41.0f, 42.6f, 44.2f})
				Out.Add(FTransform(FRotator(0.f, 180.f, 0.f), W(X, Z, 0.95f)));  // kijkt naar het westen (gang)
	}
	return Out;
}

FTransform AFFMapBuilder::GetSpectatorStart()
{
	return FTransform(FRotator(-8.f, 0.f, 0.f), W(8.0f, 10.4f, 2.2f));
}
