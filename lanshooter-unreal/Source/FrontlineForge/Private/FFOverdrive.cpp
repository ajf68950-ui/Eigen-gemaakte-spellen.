#include "FFOverdrive.h"

const TArray<FName>& FFOD::WeaponOrder()
{
	static const TArray<FName> L = { "pistol", "smg", "rifle", "shotgun", "rocket", "sniper" };
	return L;
}

int32 FFOD::WeaponSlot(FName Id) { return WeaponOrder().IndexOfByKey(Id); }

FString FFOD::WeaponShort(FName Id)
{
	static const TCHAR* N[] = { TEXT("Pistool"), TEXT("Horzel"), TEXT("FF-7"), TEXT("Donderbus"), TEXT("Hamer"), TEXT("Langboog") };
	const int32 I = WeaponSlot(Id);
	return I >= 0 ? FString(N[I]) : Id.ToString();
}

/** Mag = kogels bij oppakken, Reserve = maximum. Er wordt niet herladen. */
const TArray<FFWeaponDef>& FFOD::Weapons()
{
	static const TArray<FFWeaponDef> List = []()
	{
		TArray<FFWeaponDef> L;
		auto Add = [&L](const TCHAR* Id, const TCHAR* Name, int32 Dmg, float Head, float Interval, int32 Mag, int32 Max,
			float Hip, float Aim, float FallStart, float FallEnd, float FallMin, float Zoom, float Kick)
		{
			FFWeaponDef D;
			D.Id = Id; D.Name = FText::FromString(Name); D.Kind = D.Name;
			D.Damage = Dmg; D.HeadMult = Head; D.Interval = Interval; D.bAuto = true; D.Mag = Mag; D.Reserve = Max;
			D.SpreadHip = Hip; D.SpreadAim = Aim; D.FalloffStart = FallStart; D.FalloffEnd = FallEnd; D.FalloffMin = FallMin;
			D.Range = 250.f; D.ZoomFov = Zoom; D.Kick = Kick;
			L.Add(D);
		};
		Add(TEXT("pistol"), TEXT("P9 Pistool"), 12, 1.5f, 0.16f, 999, 999, 0.5f, 0.25f, 60, 200, 0.8f, 60, 0.23f);
		Add(TEXT("smg"), TEXT("Horzel SMG"), 9, 1.4f, 0.065f, 80, 200, 1.8f, 0.9f, 14, 45, 0.6f, 62, 0.11f);
		Add(TEXT("rifle"), TEXT("FF-7 Aanvalsgeweer"), 14, 1.5f, 0.1f, 50, 150, 0.6f, 0.3f, 60, 200, 0.8f, 50, 0.17f);
		Add(TEXT("shotgun"), TEXT("Donderbus"), 10, 1.2f, 0.95f, 10, 30, 7.5f, 6.f, 8, 25, 0.35f, 65, 1.1f);
		Add(TEXT("rocket"), TEXT("Hamer raketwerper"), 100, 1.f, 0.8f, 8, 30, 0.f, 0.f, 60, 200, 1.f, 60, 0.85f);
		Add(TEXT("sniper"), TEXT("Langboog .338"), 80, 1.8f, 1.4f, 6, 20, 0.f, 0.f, 60, 200, 0.8f, 22, 1.1f);
		return L;
	}();
	return List;
}

const TArray<FFODItem>& FFOD::Items()
{
	static const TArray<FFODItem> List = []()
	{
		TArray<FFODItem> L;
		auto Add = [&L](const TCHAR* Id, const TCHAR* Name, FLinearColor C, float Respawn, int32 Amount, bool bWeapon = false, int32 Power = -1, const TCHAR* Info = TEXT(""))
		{
			FFODItem I;
			I.Id = Id; I.Name = Name; I.Color = C; I.Respawn = Respawn; I.Amount = Amount; I.bWeapon = bWeapon; I.Power = Power; I.Info = Info;
			L.Add(I);
		};
		Add(TEXT("health"), TEXT("Verband"), FLinearColor(0.10f, 0.79f, 0.13f), 20, 25);
		Add(TEXT("health_big"), TEXT("Medkit"), FLinearColor(0.89f, 0.69f, 0.07f), 25, 50);
		Add(TEXT("mega"), TEXT("Megahart"), FLinearColor(0.05f, 0.38f, 1.f), 45, 100);
		Add(TEXT("shard"), TEXT("Pantserplaatje"), FLinearColor(0.32f, 0.52f, 0.32f), 20, 5);
		Add(TEXT("armor"), TEXT("Kogelvest"), FLinearColor(1.f, 0.6f, 0.03f), 25, 50);
		Add(TEXT("armor_heavy"), TEXT("Zwaar pantser"), FLinearColor(1.f, 0.07f, 0.03f), 30, 100);
		Add(TEXT("ammo"), TEXT("Munitie"), FLinearColor(0.6f, 0.32f, 0.1f), 20, 0);
		Add(TEXT("smg"), TEXT("Horzel SMG"), FLinearColor(0.79f, 0.79f, 0.21f), 8, 0, true);
		Add(TEXT("rifle"), TEXT("FF-7 Aanvalsgeweer"), FLinearColor(0.79f, 0.38f, 0.07f), 8, 0, true);
		Add(TEXT("shotgun"), TEXT("Donderbus"), FLinearColor(1.f, 0.21f, 0.03f), 8, 0, true);
		Add(TEXT("rocket"), TEXT("Hamer raketwerper"), FLinearColor(1.f, 0.05f, 0.02f), 8, 0, true);
		Add(TEXT("sniper"), TEXT("Langboog .338"), FLinearColor(0.13f, 0.79f, 0.32f), 8, 0, true);
		Add(TEXT("triple"), TEXT("Drieklapper"), FLinearColor(0.38f, 0.07f, 1.f), PowerRespawn, 0, false, Triple, TEXT("3x schade"));
		Add(TEXT("turbo"), TEXT("Turbo"), FLinearColor(1.f, 0.69f, 0.01f), PowerRespawn, 0, false, Turbo, TEXT("sneller lopen en schieten"));
		Add(TEXT("ghost"), TEXT("Schim"), FLinearColor(0.32f, 0.89f, 1.f), PowerRespawn, 0, false, Ghost, TEXT("bijna onzichtbaar"));
		Add(TEXT("shield"), TEXT("Bolwerk"), FLinearColor(0.89f, 0.26f, 0.02f), PowerRespawn, 0, false, Shield, TEXT("veel minder schade"));
		Add(TEXT("regen"), TEXT("Oplader"), FLinearColor(1.f, 0.05f, 0.17f), PowerRespawn, 0, false, Regen, TEXT("leven loopt op tot 200"));
		return L;
	}();
	return List;
}

const FFODItem* FFOD::FindItem(FName Id)
{
	return Items().FindByPredicate([Id](const FFODItem& I) { return I.Id == Id; });
}

FName FFOD::PowerId(int32 Power)
{
	static const FName N[] = { "triple", "turbo", "ghost", "shield", "regen" };
	return N[FMath::Clamp(Power, 0, PowerCount - 1)];
}

FLinearColor FFOD::PlayerColor(int32 PlayerId)
{
	static const FLinearColor C[] = {
		FLinearColor(0.9f, 0.3f, 0.2f), FLinearColor(0.25f, 0.5f, 0.95f), FLinearColor(0.95f, 0.75f, 0.2f), FLinearColor(0.3f, 0.8f, 0.4f),
		FLinearColor(0.75f, 0.4f, 0.9f), FLinearColor(0.95f, 0.55f, 0.2f), FLinearColor(0.3f, 0.8f, 0.85f), FLinearColor(0.9f, 0.45f, 0.65f) };
	return C[FMath::Abs(PlayerId) % UE_ARRAY_COUNT(C)];
}

// ------------------------------------------------------------------ modellen

static FFODPart Shape(uint8 Kind, FVector Loc, FVector Size, const TCHAR* Color, FRotator Rot = FRotator::ZeroRotator)
{
	FFODPart O;
	O.Shape = Kind; O.Loc = Loc; O.Size = Size; O.Rot = Rot; O.Color = FName(Color);
	return O;
}

TArray<FFODPart> FFOD::GunParts(FName Id, float& OutMuzzle)
{
	const FRotator Along(90.f, 0.f, 0.f);          // cilinder langs X
	const TCHAR* Metal = TEXT("gun_metal");
	const TCHAR* Poly = TEXT("gun_poly");
	const TCHAR* Wood = TEXT("gun_wood");
	if (Id == "pistol")
	{
		OutMuzzle = 16.f;
		return { Shape(0, FVector(6, 0, 2), FVector(19, 3.2f, 3.6f), Metal), Shape(0, FVector(-1, 0, -5), FVector(4.5f, 3, 10), Poly, FRotator(-15, 0, 0)) };
	}
	if (Id == "shotgun")
	{
		// Twee korte dikke lopen naast elkaar, houten kolf en voorhout
		OutMuzzle = 52.f;
		return {
			Shape(0, FVector(4, 0, 0), FVector(22, 7, 8), Metal),
			Shape(1, FVector(33, -2.6f, 2), FVector(5, 5, 38), Metal, Along), Shape(1, FVector(33, 2.6f, 2), FVector(5, 5, 38), Metal, Along),
			Shape(0, FVector(27, 0, -2.5f), FVector(20, 8, 4.5f), Wood),
			Shape(0, FVector(-17, 0, -4), FVector(24, 4.5f, 9), Wood, FRotator(-10, 0, 0)), Shape(0, FVector(1, 0, -8), FVector(4, 3, 9), Wood, FRotator(-20, 0, 0)) };
	}
	if (Id == "rocket")
	{
		// Dikke buis met kraag, handvat en vizierblok
		OutMuzzle = 48.f;
		return {
			Shape(1, FVector(8, 0, 2), FVector(12, 12, 74), Poly, Along), Shape(1, FVector(43, 0, 2), FVector(16, 16, 9), Metal, Along),
			Shape(1, FVector(-27, 0, 2), FVector(15, 15, 8), Metal, Along), Shape(1, FVector(16, 0, 2), FVector(13, 13, 4), TEXT("gun_red"), Along),
			Shape(0, FVector(4, 0, -9), FVector(4, 3.4f, 12), Metal, FRotator(-12, 0, 0)), Shape(0, FVector(22, 0, -8), FVector(4, 3.4f, 9), Metal),
			Shape(0, FVector(10, -7, 8), FVector(10, 3, 6), Metal) };
	}
	const bool bSniper = Id == "sniper", bSmg = Id == "smg";
	const float Recv = bSniper ? 46.f : (bSmg ? 26.f : 38.f), Barrel = bSniper ? 52.f : (bSmg ? 10.f : 28.f);
	TArray<FFODPart> L = {
		Shape(0, FVector(Recv * 0.5f - 8.f, 0, 0), FVector(Recv, 5, 8), Metal),
		Shape(1, FVector(Recv - 8.f + Barrel * 0.5f, 0, 1.5f), FVector(2.6f, 2.6f, Barrel), Metal, Along),
		Shape(0, FVector(Recv - 10.f, 0, 0), FVector(14, 5.5f, 6), Poly),
		Shape(0, FVector(-17, 0, -3), FVector(bSmg ? 12.f : 20.f, 4.2f, 9), bSniper ? Wood : Poly, FRotator(-6, 0, 0)),
		Shape(0, FVector(10, 0, bSmg ? -12.f : -9.f), FVector(5, 3, bSmg ? 18.f : 12.f), Metal) };
	if (bSniper) L.Add(Shape(1, FVector(10, 0, 8), FVector(5, 5, 26), Metal, Along));
	OutMuzzle = Recv - 8.f + Barrel;
	return L;
}

TArray<FFODPart> FFOD::ItemParts(FName Id)
{
	const TCHAR* Glow = TEXT("glow");
	const TCHAR* Solid = TEXT("solid");
	const TCHAR* Dark = TEXT("dark");
	const TCHAR* White = TEXT("white");
	const FRotator Face(90.f, 0.f, 0.f);           // schijf rechtop
	const FFODItem* I = FindItem(Id);
	if (I && I->bWeapon) { float M; return GunParts(Id, M); }
	if (Id == "health" || Id == "health_big")
	{
		const float S = Id == "health" ? 30.f : 42.f;   // koffertje met kruis
		return { Shape(0, FVector::ZeroVector, FVector(S * 0.55f, S, S * 0.7f), White),
			Shape(0, FVector::ZeroVector, FVector(S * 0.58f, S * 0.5f, S * 0.15f), Glow), Shape(0, FVector::ZeroVector, FVector(S * 0.58f, S * 0.15f, S * 0.5f), Glow) };
	}
	if (Id == "mega")                              // hart: twee bollen en een omgekeerde kegel
	{
		return { Shape(2, FVector(0, -11, 8), FVector(34), Glow), Shape(2, FVector(0, 11, 8), FVector(34), Glow),
			Shape(3, FVector(0, 0, -15), FVector(46, 46, 36), Glow, FRotator(180, 0, 0)), Shape(1, FVector(0, 0, -34), FVector(40, 40, 3), White) };
	}
	if (Id == "shard") return { Shape(0, FVector::ZeroVector, FVector(5, 20, 20), Solid, FRotator(0, 0, 45)), Shape(0, FVector::ZeroVector, FVector(7, 11, 11), Glow, FRotator(0, 0, 45)) };
	if (Id == "armor" || Id == "armor_heavy")
	{
		TArray<FFODPart> L = { Shape(0, FVector::ZeroVector, FVector(20, 38, 42), Solid), Shape(0, FVector(0, 0, 2), FVector(24, 26, 24), Dark),
			Shape(0, FVector(0, -14, 27), FVector(18, 9, 16), Dark), Shape(0, FVector(0, 14, 27), FVector(18, 9, 16), Dark), Shape(0, FVector(0, 0, 4), FVector(25, 12, 5), Glow) };
		if (Id == "armor_heavy") { L.Add(Shape(2, FVector(0, -25, 20), FVector(24), Solid)); L.Add(Shape(2, FVector(0, 25, 20), FVector(24), Solid)); }
		return L;
	}
	if (Id == "ammo")
	{
		TArray<FFODPart> L = { Shape(0, FVector::ZeroVector, FVector(26, 42, 24), Solid), Shape(0, FVector(0, 0, 10), FVector(28, 44, 4), Dark) };
		for (int32 K = -1; K <= 1; K++) { L.Add(Shape(1, FVector(0, K * 10.f, 19), FVector(6, 6, 16), Glow)); L.Add(Shape(3, FVector(0, K * 10.f, 30), FVector(6, 6, 6), Dark)); }
		return L;
	}
	if (Id == "triple")                            // drie bollen om elkaar
	{
		TArray<FFODPart> L;
		for (int32 K = 0; K < 3; K++) { const float A = K * 2.f * PI / 3.f; L.Add(Shape(2, FVector(FMath::Cos(A), FMath::Sin(A), 0) * 19.f, FVector(28), Glow)); }
		return L;
	}
	if (Id == "turbo") return { Shape(3, FVector(0, 0, -10), FVector(44, 44, 24), Glow), Shape(3, FVector(0, 0, 14), FVector(36, 36, 24), Glow), Shape(1, FVector(0, 0, -25), FVector(30, 30, 3), White) };
	if (Id == "ghost") return { Shape(2, FVector::ZeroVector, FVector(60), TEXT("haze")), Shape(2, FVector::ZeroVector, FVector(24), Glow) };
	if (Id == "shield") return { Shape(1, FVector::ZeroVector, FVector(60, 60, 6), Solid, Face), Shape(1, FVector::ZeroVector, FVector(40, 40, 9), Glow, Face), Shape(1, FVector::ZeroVector, FVector(14, 14, 12), White, Face) };
	// regen: batterij
	TArray<FFODPart> L = { Shape(1, FVector::ZeroVector, FVector(32, 32, 40), Dark), Shape(1, FVector(0, 0, 23), FVector(12, 12, 7), White) };
	for (int32 K = 0; K < 3; K++) L.Add(Shape(1, FVector(0, 0, -12.f + K * 12.f), FVector(34, 34, 7), Glow));
	return L;
}
