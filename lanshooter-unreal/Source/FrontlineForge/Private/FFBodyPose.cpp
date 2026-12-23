#include "FFBodyPose.h"
#include "FFWeapons.h"

/** Waarde bij staan, hurken en liggen, vloeiend ertussen. */
static FVector MixPose(float Low, const FVector& Stand, const FVector& Crouch, const FVector& Prone)
{
	return Low <= 1.f ? FMath::Lerp(Stand, Crouch, Low) : FMath::Lerp(Crouch, Prone, Low - 1.f);
}

static float RaySphere(const FVector& O, const FVector& D, const FVector& C, float R)
{
	const FVector OC = O - C;
	const double B = OC | D, H = B * B - ((OC | OC) - R * R);
	if (H < 0.0) return -1.f;
	const double T = -B - FMath::Sqrt(H);
	return T >= 0.0 ? float(T) : -1.f;
}

static float RayCapsule(const FVector& O, const FVector& D, const FVector& A, const FVector& B, float R)
{
	const FVector BA = B - A, OA = O - A;
	const double BaBa = BA | BA, BaRd = BA | D, BaOa = BA | OA, RdOa = D | OA, OaOa = OA | OA;
	const double QA = BaBa - BaRd * BaRd, QB = BaBa * RdOa - BaOa * BaRd, QC = BaBa * OaOa - BaOa * BaOa - R * R * BaBa;
	double Y;
	if (QA > 1e-6 * BaBa)
	{
		const double H = QB * QB - QA * QC;
		if (H < 0.0) return -1.f;
		const double T = (-QB - FMath::Sqrt(H)) / QA;
		Y = BaOa + T * BaRd;
		if (Y > 0.0 && Y < BaBa) return T >= 0.0 ? float(T) : -1.f;
	}
	else if (QC > 0.0) return -1.f;           // evenwijdig aan de as en ernaast
	else Y = BaRd > 0.0 ? 0.0 : BaBa;         // recht van voren of van achteren: eerst de dop
	return RaySphere(O, D, Y <= 0.0 ? A : B, R);
}

FVector FFBodyPose::World(const FVector& Feet, FVector Local, float Side) const
{
	const float L = LeanNow();
	Local.Y += L * Side;
	Local.Z -= FMath::Abs(L) * Side * 0.18f;    // schuin = ook iets lager
	return Feet + FRotator(0.f, Yaw, 0.f).RotateVector(Local);
}

FVector FFBodyPose::Eye(const FVector& Feet) const
{
	return World(Feet, MixPose(Low, FVector(4, 0, 156), FVector(4, 0, 116), FVector(20, 0, 46)), LeanSide);
}

bool FFBodyPose::RayHits(const FVector& O, const FVector& D, const FVector& Feet, float& OutDist, bool& bOutHead) const
{
	bOutHead = false;
	const FVector HeadC = World(Feet, MixPose(Low, FVector(0, 0, 168), FVector(0, 0, 130), FVector(11, 0, 48)), LeanSide);
	const FVector Chest = World(Feet, MixPose(Low, FVector(0, 0, 138), FVector(0, 0, 102), FVector(-2, 0, 25)), 27.f);
	const FVector Hip = World(Feet, MixPose(Low, FVector(0, 0, 95), FVector(0, 0, 60), FVector(-48, 0, 22)), 13.f);
	const FVector Foot = World(Feet, MixPose(Low, FVector(0, 0, 25), FVector(10, 0, 25), FVector(-130, 0, 18)), 0.f);
	const float R = Low <= 1.f ? 32.f : FMath::Lerp(32.f, 23.f, Low - 1.f);

	const float TH = RaySphere(O, D, HeadC, 17.f);
	const float T1 = RayCapsule(O, D, Hip, Chest, R), T2 = RayCapsule(O, D, Foot, Hip, R);
	const float TB = T1 < 0.f ? T2 : (T2 < 0.f ? T1 : FMath::Min(T1, T2));
	if (TH >= 0.f && (TB < 0.f || TH <= TB)) { OutDist = TH; bOutHead = true; return true; }
	if (TB < 0.f) return false;
	OutDist = TB;
	// Staand en gehurkt steekt de romp-capsule tot in de hals: daarboven is ook hoofd.
	if (Low < 1.2f) bOutHead = (O + D * TB).Z - Feet.Z > FMath::Lerp(FFWeapons::HeadHeight, 114.f, Low);
	return true;
}
