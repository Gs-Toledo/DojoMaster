# Market Research: Martial Arts Academy Management Apps

## 1. Competitor Landscape

Generic gym tools (e.g., Mindbody, Wodify) often struggle with martial arts workflows like belt/stripe progression, family billing, and promotion testing. The leading purpose-built platforms break down as follows:

| Platform | Target Segment | Pricing Model | Key Strengths | Common Weaknesses |
| :--- | :--- | :--- | :--- | :--- |
| **Gymdesk** *(formerly Martial Arts on Rails)* | Modern independent academies (BJJ, MMA, Karate) | Tiered by active members (~$75–$240+/mo); all features included on every tier | Clean UI, strong belt/stripe tracking, family accounts, POS, lead CRM, Smoothcomp tournament integration | Costs scale up as member count grows |
| **Kicksite** | Small-to-mid traditional dojos (Karate, Taekwondo) | Tiered by student count (~$49–$199/mo); core features bundled | Purpose-built for traditional dojos, straightforward belt testing & parent communication | Less modern UI and lighter automation than newer tools |
| **Zen Planner** | Established mid-to-large multi-discipline schools | Tiered by active members (~$99–$289+/mo) + paid add-ons (marketing, website) | Mature billing, deep reporting, staff payroll/commissions, SugarWOD integration | Steep setup/learning curve; modular add-ons get expensive |
| **Spark Membership** | Growth-focused, larger schools | Flat-rate (~$199/mo regardless of member count) | Aggressive lead-capture funnels, automated SMS/email retention, staff task management | High entry cost for small schools; heavier sales/contract pressure |
| **Martialytics** | Budget-conscious traditional clubs | Low-cost tiered (~$69–$129/mo); all features & unlimited locations | Simple, affordable, barcode/scanner attendance, no feature paywalls | Fewer advanced CRM/marketing integrations |
| **Challengers** *(DojoMesh, Gym Admin, Kombat Evolve)* | Small/growing schools avoiding per-member hikes | Free tiers (up to ~50 students) or flat-rate (~$50–$59/mo) | Predictable flat pricing, deep combat-sport grading matrices | Smaller ecosystems and fewer third-party integrations |

---

## 2. Feature Landscape by Domain

### A. Martial Arts-Specific (Core Differentiator vs. Generic Gym Software)
- **Rank, Belt & Stripe Tracking:** Custom rank ladders per discipline (e.g., BJJ belts + stripes, Karate/Taekwondo Kyu/Dan, kids vs. adult tracks).
- **Automated Promotion Eligibility:** Rules combining minimum class count, time-in-grade, and instructor sign-off to flag students ready for grading.
- **Belt Testing / Grading Events:** Event creation, invitations, test fee collection, grading sheets, and bulk rank promotions.
- **Curriculum & Skill Tracking:** Technique checklists or video libraries mapped to each belt level.

### B. Student, Family & Attendance Management
- **Family & Guardian Hierarchies:** Linking parents/guardians to multiple children under one billing account with sibling discounts, while tracking each student's attendance and rank separately.
- **Class Scheduling & Mat Capacity:** Recurring schedules across multiple disciplines (Gi, No-Gi, Kids, Sparring, Open Mat) with room/mat capacity limits and waitlists.
- **Check-in & Attendance:** Front-desk tablet kiosk, QR/barcode scan, mobile app check-in, or instructor roll call.
- **Digital Waivers & Onboarding:** Combat-sport liability waivers (including minor/guardian signatures) and photo/video releases stored on the student profile.

### C. Billing, Memberships & Retail
- **Recurring Billing & Plans:** Monthly subscriptions, class packs, drop-ins, annual plans, freezes/pauses, and family/sibling discounts.
- **Failed Payment Recovery (Dunning):** Automated card/bank retries, overdue alerts, and self-service payment method updates.
- **Point of Sale (POS) & Inventory:** Selling gis, belts, rashguards, gloves, and drinks, charged directly to the member's card on file.

### D. Lead Management (CRM) & Communication
- **Trial Class Funnels:** Embeddable website forms for booking a free trial, with automated reminders and follow-up sequences to convert leads into members.
- **Member & Parent Messaging:** Email, SMS, push notifications, or WhatsApp integration for schedule changes, test invites, and absence alerts (retention triggers when a student hasn't trained in X days).

### E. Operations & Reporting
- **Role-Based Access Control (RBAC):** Distinct permissions for Owners, Front Desk, Instructors, Students, and Parents.
- **Dashboards & Analytics:** Active members, churn/retention rate, Monthly Recurring Revenue (MRR), overdue payments, and attendance trends.
- **Staff & Payroll Tracking:** Instructor class logs and per-class or commission-based pay calculation.
- **Multi-Location Support:** Managing multiple branches under one organization.

---

## 3. Common User Pain Points & Market Gaps

Based on reviews and community discussions (Reddit, G2, Capterra), academy owners and students repeatedly complain about:

1. **The "1st of the Month" Billing Headache:** Clunky failed-payment handling, broken sibling discount logic, and opaque payment gateway fees.
2. **Sluggish Member Mobile Apps:** White-labeled apps that feel dated, log users out constantly, or make class booking/check-in frustrating.
3. **Siloed Attendance & Grading:** Instructors still manually cross-referencing attendance logs with spreadsheets to see who is eligible for a stripe or belt test.
4. **Poor Family Account Modeling:** Platforms treating kids and parents as separate unlinked records, causing billing and communication messes.
5. **Pricing Penalty for Growth:** Tiered per-member pricing that jumps sharply as a school grows, paired with annual lock-in contracts.
6. **Fragmented Tooling:** Needing separate tools for waivers, WhatsApp/SMS messaging, and tournament tracking.

---

## 4. Feature Prioritization Framework (To Guide Requirements)

| Tier | Features | Purpose |
| :--- | :--- | :--- |
| **1. Core / MVP** | Student & family profiles, class schedule, attendance check-in (kiosk/instructor), belt & stripe tracking with eligibility rules, recurring billing/plans, basic owner dashboard | Minimum viable system to run daily academy operations |
| **2. Retention & Experience** | Student/parent portal or mobile app, digital waivers, automated payment retries, belt testing event management, absence/retention alerts | Reduces admin churn and improves member experience |
| **3. Growth & Monetization** | Trial/lead CRM funnel, POS & gear inventory, automated email/SMS/WhatsApp campaigns, curriculum/video library | Drives new student acquisition and extra revenue |
| **4. Scale / Enterprise** | Multi-location management, instructor payroll, access control (turnstiles/keycards), tournament integrations (e.g., Smoothcomp) | Supports large or franchise academies |

---

## 5. Brazilian Market Context (Local Competitors & Billing APIs)

### Local Competitors
| Platform | Target Segment | Pricing Model | Strengths / Gaps for Martial Arts |
| :--- | :--- | :--- | :--- |
| **Next Fit** | Small-to-mid gyms & CTs | Custom quote by active students & modules | Popular in Brazil, intuitive UI, student app included, Next Fit Pay. Generalist fitness roots—martial arts grading is secondary. |
| **Tecnofit** | Mid-to-large studios & CrossFit/fight gyms | Tiered (~R$ 149–189/mo Starter up to ~R$ 840/mo Pro + setup fee) | Strong recurring billing (card + boleto), multi-CNPJ, BI reports. Heavy and expensive for a lean academy. |
| **ABC Evo** *(W12)* | Large chains & franchises | Enterprise quote | High-end retention analytics, Vindi integration, access control. Overkill for independent academies. |
| **Niche Tools** *(BJJ Gestão, Fitblox, Dojoweb)* | Combat sports / BJJ academies | Lower monthly tiers | Native belt/stripe history and class-to-graduation tracking, though smaller ecosystems than generalist tools. |

### Automated Boleto / Pix + WhatsApp Billing Stack (Brazil)
To automate recurring **boleto** (and **Bolix**—boleto with embedded Pix QR code) generation and WhatsApp delivery:

| Gateway | Boleto / Bolix | Pix via API | Recurring Subscriptions | WhatsApp Delivery |
| :--- | :--- | :--- | :--- | :--- |
| **Asaas** | ~R$ 0,99–3,49 per paid boleto | ~R$ 0,99–1,99 per paid Pix | Native API subscriptions & dunning (SMS/Email built-in) | Via webhook + WhatsApp Cloud API or partner tools |
| **Efí (Gerencianet)** | ~R$ 3,45 per paid Bolix (free to issue) | ~1,19% per Pix charge | Strong developer API for scheduled subscriptions | Via webhook + WhatsApp Cloud API or custom bot |
| **Mercado Pago** | Standard market boleto fee | Competitive % / fixed | Subscription API is primarily credit-card focused | Via custom bot / payment links |

**Key Insight:** You do **not** need to build bank-level boleto generation from scratch. Connecting your backend to **Asaas** or **Efí** lets you issue registered boletos/Bolix on demand, receive automatic payment confirmation via webhooks (auto-marking students as "Paid"), and trigger your WhatsApp bot before and after the due date.
