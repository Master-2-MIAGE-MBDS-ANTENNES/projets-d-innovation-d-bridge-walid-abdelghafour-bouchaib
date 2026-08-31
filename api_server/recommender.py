
import logging
from dataclasses import dataclass, field
from typing import List, Optional

from .stenosis import CarotidStenosisResult, StenosisAnalysisResult

logger = logging.getLogger(__name__)

@dataclass
class PatientContext:
    age: int = 65
    sex: str = "M"
    symptomatic: bool = False
    recent_tia: bool = False
    recent_stroke: bool = False
    amaurosis_fugax: bool = False
    hypertension: bool = False
    diabetes: bool = False
    smoking: bool = False
    dyslipidemia: bool = False
    coronary_disease: bool = False
    heart_failure: bool = False
    renal_insufficiency: bool = False
    contralateral_occlusion: bool = False
    surgical_risk_score: int = 0
    patient_id: str = ""
    patient_name: str = ""

@dataclass
class TherapeuticRecommendation:
    surgery_recommended: bool = False
    recommendation_label: str = ""
    urgency: str = "programmée"
    procedure: str = ""

    success_rate_percent: float = 0.0
    complication_risk_percent: float = 0.0
    stroke_risk_medical_5y: float = 0.0

    arguments_for: List[str] = field(default_factory=list)
    arguments_against: List[str] = field(default_factory=list)
    justification: str = ""

    right_stenosis_text: str = ""
    left_stenosis_text: str = ""
    combined_involvement_percent: float = 0.0

    guidelines_reference: str = "ESC/ESVS 2023 — AHA/ASA 2021"
    confidence_level: str = "élevée"
    recommend_multidisciplinary: bool = False

def _compute_surgical_risk_score(ctx: PatientContext) -> int:
    score = ctx.surgical_risk_score * 2
    if ctx.age > 80:
        score += 3
    elif ctx.age > 75:
        score += 1
    if ctx.heart_failure:
        score += 2
    if ctx.renal_insufficiency:
        score += 2
    if ctx.coronary_disease:
        score += 1
    if ctx.hypertension:
        score += 1
    if ctx.diabetes:
        score += 1
    if ctx.smoking:
        score += 1
    return score

def _surgical_risk_category(risk_score: int) -> str:
    if risk_score <= 2:
        return "faible"
    elif risk_score <= 5:
        return "modéré"
    else:
        return "élevé"

def _estimate_stroke_risk_without_surgery(
    nascet: float, symptomatic: bool
) -> float:
    if symptomatic:
        if nascet >= 70:
            return 26.0
        elif nascet >= 50:
            return 15.7
        else:
            return 10.0
    else:
        if nascet >= 70:
            return 11.0
        elif nascet >= 50:
            return 6.0
        else:
            return 3.0

def _estimate_surgery_success_rate(
    nascet: float, risk_score: int, symptomatic: bool, ctx: PatientContext
) -> tuple:
    base_complication = 2.5

    if risk_score >= 6:
        base_complication += 3.0
    elif risk_score >= 3:
        base_complication += 1.5

    if ctx.contralateral_occlusion:
        base_complication += 1.0
    if ctx.age > 80:
        base_complication += 1.0
    if ctx.recent_stroke:
        base_complication += 0.5

    success_rate = max(0, 100.0 - base_complication)
    return round(success_rate, 1), round(base_complication, 1)

def _format_stenosis_text(result: Optional[CarotidStenosisResult], label: str) -> str:
    if result is None:
        return f"Carotide {label} : non analysée"
    return (
        f"Carotide {label} obstruée à {result.nascet_percent:.0f}% (NASCET) "
        f"/ {result.ecst_percent:.0f}% (ECST) — Sévérité : {result.severity}"
    )

def generate_recommendation(
    stenosis: StenosisAnalysisResult,
    ctx: PatientContext,
) -> TherapeuticRecommendation:
    rec = TherapeuticRecommendation()

    rec.right_stenosis_text = _format_stenosis_text(stenosis.right_carotid, "droite")
    rec.left_stenosis_text  = _format_stenosis_text(stenosis.left_carotid,  "gauche")
    rec.combined_involvement_percent = stenosis.combined_involvement_percent

    nascet_values = []
    if stenosis.right_carotid:
        nascet_values.append(stenosis.right_carotid.nascet_percent)
    if stenosis.left_carotid:
        nascet_values.append(stenosis.left_carotid.nascet_percent)
    max_nascet = max(nascet_values) if nascet_values else 0.0

    risk_score = _compute_surgical_risk_score(ctx)
    risk_category = _surgical_risk_category(risk_score)

    stroke_risk_5y = _estimate_stroke_risk_without_surgery(max_nascet, ctx.symptomatic)
    success_rate, complication_risk = _estimate_surgery_success_rate(
        max_nascet, risk_score, ctx.symptomatic, ctx
    )
    rec.success_rate_percent       = success_rate
    rec.complication_risk_percent  = complication_risk
    rec.stroke_risk_medical_5y     = stroke_risk_5y

    if max_nascet >= 70 and ctx.symptomatic:
        if risk_category == "faible":
            rec.surgery_recommended   = True
            rec.recommendation_label  = "Endartériectomie carotidienne (CEA) recommandée"
            rec.procedure             = "Endartériectomie carotidienne (CEA)"
            rec.urgency               = "rapide" if ctx.recent_tia else "programmée"
            rec.arguments_for = [
                f"Sténose sévère NASCET {max_nascet:.0f}% ≥ 70% avec symptômes neurologiques",
                f"Réduction du risque d'AVC à 5 ans : {stroke_risk_5y:.0f}% → ~{complication_risk:.1f}% (bénéfice net majeur)",
                "Recommandation de niveau I — ESC/ESVS 2023",
                f"Risque chirurgical {risk_category} compatible avec l'intervention",
            ]
            rec.arguments_against = []
            if ctx.recent_stroke:
                rec.arguments_against.append(
                    "AVC récent : délai optimal 2–4 semaines avant CEA recommandé"
                )
            rec.justification = (
                f"La sténose carotidienne sévère ({max_nascet:.0f}% NASCET) chez un patient "
                f"symptomatique représente une indication chirurgicale de classe I selon les "
                f"guidelines ESC/ESVS 2023. Le bénéfice absolu de la CEA est démontré avec "
                f"une réduction du risque d'AVC ipsilatéral de {stroke_risk_5y:.0f}% à 5 ans "
                f"sous traitement médical seul, contre un risque péri-opératoire estimé à "
                f"{complication_risk:.1f}%. Le risque chirurgical du patient est {risk_category}."
            )
        elif risk_category == "modéré":
            rec.surgery_recommended   = True
            rec.recommendation_label  = "CEA recommandée — risque modéré à surveiller"
            rec.procedure             = "Endartériectomie carotidienne (CEA) ou CAS selon évaluation"
            rec.urgency               = "programmée"
            rec.recommend_multidisciplinary = True
            rec.arguments_for = [
                f"Sténose sévère NASCET {max_nascet:.0f}% — indication chirurgicale forte",
                f"Risque d'AVC sans intervention : {stroke_risk_5y:.0f}% à 5 ans",
            ]
            rec.arguments_against = [
                f"Risque chirurgical {risk_category} — à discuter en équipe pluridisciplinaire",
                "Envisager stenting carotidien (CAS) comme alternative si CEA contre-indiquée",
            ]
            rec.justification = (
                f"Indication chirurgicale présente (NASCET {max_nascet:.0f}%, symptomatique) "
                f"mais le profil de risque {risk_category} du patient nécessite une discussion "
                f"en réunion de concertation pluridisciplinaire (RCP). Le stenting carotidien (CAS) "
                f"peut être envisagé si l'endartériectomie est contre-indiquée."
            )
        else:
            rec.surgery_recommended   = False
            rec.recommendation_label  = "Traitement médical optimal — chirurgie contre-indiquée"
            rec.procedure             = "Traitement médical optimal (statines haute intensité + antiplaquettaires)"
            rec.urgency               = "non indiquée"
            rec.recommend_multidisciplinary = True
            rec.arguments_for = []
            rec.arguments_against = [
                f"Risque chirurgical {risk_category} — risque de complication péri-opératoire {complication_risk:.1f}% > bénéfice attendu",
                "L'âge avancé, la comorbidité cardiaque/rénale augmentent le risque péri-opératoire",
            ]
            rec.arguments_for = [
                "Traitement médical optimisé (atorvastatine 80 mg, aspirine 75–100 mg) efficace",
                f"Risque d'AVC sous traitement médical : {stroke_risk_5y:.0f}% à 5 ans — acceptable vs risque chirurgical",
            ]
            rec.justification = (
                f"Malgré une sténose sévère ({max_nascet:.0f}% NASCET), le risque chirurgical "
                f"péri-opératoire estimé ({complication_risk:.1f}%) est jugé trop élevé au regard "
                f"du profil de comorbidités du patient. Le traitement médical optimal "
                f"(statines haute intensité, anticoagulants/antiplaquettaires, contrôle des FRCV) "
                f"est recommandé. Réévaluation à 6 mois."
            )
            rec.confidence_level = "modérée"

    elif 50 <= max_nascet < 70 and ctx.symptomatic:
        rec.surgery_recommended   = True
        rec.recommendation_label  = "CEA à discuter en RCP — sténose modérée symptomatique"
        rec.procedure             = "Endartériectomie carotidienne (CEA) — décision individualisée"
        rec.urgency               = "programmée"
        rec.recommend_multidisciplinary = True
        rec.arguments_for = [
            f"Sténose modérée NASCET {max_nascet:.0f}% avec symptômes neurologiques",
            "Réduction du risque d'AVC démontrée (NASCET trial) dans cette tranche",
            f"Risque d'AVC sans traitement chirurgical : {stroke_risk_5y:.0f}% à 5 ans",
        ]
        rec.arguments_against = [
            "Bénéfice chirurgical moins net que pour les sténoses > 70%",
            f"Risque chirurgical {risk_category} à intégrer dans la balance bénéfice/risque",
        ]
        rec.justification = (
            f"La sténose modérée ({max_nascet:.0f}% NASCET) chez un patient symptomatique "
            f"constitue une indication de classe IIa selon les guidelines. La décision doit "
            f"être individualisée en RCP, en tenant compte du risque chirurgical ({risk_category}), "
            f"de l'anatomie de la lésion et des préférences du patient."
        )
        rec.confidence_level = "modérée"

    elif max_nascet >= 60 and not ctx.symptomatic:
        if risk_category == "faible" and ctx.age < 75:
            rec.surgery_recommended   = True
            rec.recommendation_label  = "CEA envisageable — sténose sévère asymptomatique"
            rec.procedure             = "Endartériectomie carotidienne (CEA)"
            rec.urgency               = "programmée"
            rec.recommend_multidisciplinary = True
            rec.arguments_for = [
                f"Sténose asymptomatique NASCET {max_nascet:.0f}% ≥ 60% — indication IIb",
                f"Risque chirurgical {risk_category}, patient < 75 ans",
                "Espérance de vie suffisante pour bénéficier de l'intervention (ACAS/ACST)",
            ]
            rec.arguments_against = [
                "Bénéfice absolu limité chez l'asymptomatique vs traitement médical moderne",
                "Traitement médical optimal peut suffire dans certains cas",
            ]
            rec.justification = (
                f"Chez un patient asymptomatique avec sténose de {max_nascet:.0f}% NASCET, "
                f"la CEA peut être envisagée si le risque chirurgical est < 3% (centres experts) "
                f"et si l'espérance de vie est > 5 ans (ESC classe IIb). Discussion en RCP recommandée."
            )
            rec.confidence_level = "modérée"
        else:
            rec.surgery_recommended   = False
            rec.recommendation_label  = "Traitement médical — surveillance active recommandée"
            rec.procedure             = "Traitement médical optimal + surveillance échographique"
            rec.urgency               = "non indiquée"
            rec.arguments_for = [
                "Traitement médical intensif (statines, antiplaquettaires) — efficacité démontrée",
                f"Risque chirurgical {risk_category} défavorable ou âge > 75 ans",
                "Surveillance Doppler tous les 6 mois",
            ]
            rec.arguments_against = []
            rec.justification = (
                f"La sténose asymptomatique de {max_nascet:.0f}% NASCET ne justifie pas "
                f"d'intervention chirurgicale en raison du profil de risque du patient. "
                f"Le traitement médical optimal avec surveillance échographique semestrielle "
                f"est recommandé."
            )

    else:
        rec.surgery_recommended   = False
        rec.recommendation_label  = "Traitement médical — pas d'indication chirurgicale"
        rec.procedure             = "Traitement médical optimal"
        rec.urgency               = "non indiquée"
        rec.arguments_for = [
            f"Sténose NASCET {max_nascet:.0f}% < 50% — pas d'indication chirurgicale (ESC classe III)",
            "Traitement médical optimal : statines, contrôle des facteurs de risque",
            f"Risque d'AVC sous traitement médical : {stroke_risk_5y:.0f}% à 5 ans — acceptable",
        ]
        rec.arguments_against = []
        rec.justification = (
            f"La sténose carotidienne ({max_nascet:.0f}% NASCET) est insuffisante "
            f"pour justifier une intervention chirurgicale selon les guidelines "
            f"internationaux. La prise en charge médicale des facteurs de risque "
            f"cardiovasculaires est prioritaire."
        )

    risk_factors_present = []
    if ctx.hypertension:       risk_factors_present.append("HTA")
    if ctx.diabetes:           risk_factors_present.append("diabète")
    if ctx.smoking:            risk_factors_present.append("tabagisme")
    if ctx.dyslipidemia:       risk_factors_present.append("dyslipidémie")
    if ctx.coronary_disease:   risk_factors_present.append("coronaropathie")
    if ctx.heart_failure:      risk_factors_present.append("insuffisance cardiaque")
    if ctx.renal_insufficiency:risk_factors_present.append("insuffisance rénale")

    if risk_factors_present and rec.surgery_recommended is False:
        rec.arguments_for.append(
            f"Facteurs de risque cardiovasculaire à traiter : {', '.join(risk_factors_present)}"
        )

    return rec
