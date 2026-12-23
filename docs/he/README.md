---
title: "תיעוד Nelsar.Axia"
parent: "עברית"
nav_order: 1
permalink: /he/documentation/
lang: he
dir: rtl
description: >-
  היכן להתחיל ומה מכסה כל עמוד בתיעוד של Nelsar.Axia.
---

# תיעוד Nelsar.Axia

Nelsar.Axia היא מסוף אינטרנט ו-REST API באירוח עצמי לניהול Active Directory, OpenLDAP וספריות LDAP
אחרות: משתמשים, קבוצות, יחידות ארגוניות וחשבונות מחשב, עם תפקידים הממופים מקבוצות ספרייה,
יומן ביקורת והקצאה המונית.

קובץ ה-[README](https://github.com/Nelsar/Axia#readme) הוא הגרסה הקצרה. תיקייה זו היא הגרסה
המלאה: כל תכונה, כל הגדרה, והפרטים שנעשים חשובים רק כשמריצים את המערכת מול ספרייה אמיתית.

## התחילו כאן

| אם ברצונכם… | קראו את |
| --- | --- |
| לראות את המערכת פועלת תוך חמש דקות | [התקנה ← התחלה מהירה](installation.md#path-1-docker-quick-start) |
| להריץ מקוד המקור מול הספרייה שלכם | [התקנה ← מקוד המקור](installation.md#path-2-from-source-against-your-directory) |
| לפתח מול ספרייה מציאותית במחשב שלכם | [ספריית בדיקה מקומית](local-directory.md) |
| להתקין ב-Windows כשירות | [תוכנית ההתקנה ל-Windows](installation-windows.md) |
| להעלות לשימוש מול משתמשים אמיתיים | [פריסה בסביבת ייצור](production.md) |

## מדריך עזר

| עמוד | מה הוא מכסה |
| --- | --- |
| [סקירה כללית](overview.md) | ממה בנוי היישום והמושגים שבהם משתמש שאר התיעוד: ספריות, הפעלות (sessions), תפקידים, הרשאות ומזהי רשומות. |
| [התקנה](installation.md) | דרישות ותלויות, ושלוש הדרכים להרים מופע פעיל. |
| [תוכנית ההתקנה ל-Windows](installation-windows.md) | קובץ ה-MSI: שירות Windows ללא Docker, התקנות שקטות, שדרוגים ופריסה מקטלוג. |
| [ספריית בדיקה מקומית](local-directory.md) | סביבת הפיתוח של OpenLDAP ב-`deploy/dev`: דומיין במבנה AD עם כ-1,500 חשבונות, כ-2,000 מחשבים וכ-110 קבוצות. |
| [פריסה בסביבת ייצור](production.md) | תמונת קונטיינר, סודות, פרוקסי הפוך (reverse proxy) ו-TLS, חשבון ה-bind, שמירת נתונים (persistence), שדרוגים ורשימת תיוג. |
| [מדריך הגדרות](configuration.md) | כל הגדרה, ערך ברירת המחדל שלה, והתצורות שבהן ה-API מסרב לעלות. |
| [ספריות](directories.md) | Active Directory ו-OpenLDAP, אבטחת חיבורים, מספר ספריות במקביל, מעבר לגיבוי בעת כשל (failover), מה נקרא ומה נכתב. |
| [בקרת גישה](access-control.md) | תפקידים, קטלוג ההרשאות, מיפוי תפקידים, וחשבונות וקבוצות מוגנים. |
| [תכונות](features.md) | משתמשים, פעולות אצווה, מחולל שמות המשתמש (login generator), קבוצות, יחידות ארגוניות, מחשבים, יומן ביקורת, הגבלות קצב (rate limits) ומסוף הניהול. |
| [REST API](api.md) | מוסכמות — אימות, כותרות (headers), דפדוף (paging), שגיאות — וכל נקודת קצה (endpoint). |
| [תפעול](operations.md) | רישום לוגים ושליחת לוגים, מסד הנתונים ומיגרציות, מטמון (caches) וגיבויים. |
| [פתרון תקלות](troubleshooting.md) | סירובי עלייה, כשלי התחברות ורשימות חריגות, כולל הגורמים להן. |
| [פיתוח](development.md) | ארכיטקטורה, בנייה, בדיקות, והמוסכמות שהבדיקות אוכפות. |

## במקומות אחרים במאגר

- [SECURITY.md](https://github.com/Nelsar/Axia/blob/main/SECURITY.md) — מודל האמון, המגבלות
  הידועות, וכיצד לדווח על פגיעות אבטחה. קראו את המגבלות הידועות לפני הפריסה.
- [CONTRIBUTING.md](https://github.com/Nelsar/Axia/blob/main/CONTRIBUTING.md) — כיצד להריץ את מה
  ש-CI מריץ, והמוסכמות שבקשות משיכה (pull requests) נדרשות לעמוד בהן.
- [ROADMAP.md](https://github.com/Nelsar/Axia/blob/main/ROADMAP.md) — מה מתוכנן, ומה טרם
  הושלם.
- [frontend/README.md](https://github.com/Nelsar/Axia/blob/main/frontend/README.md) — המבנה
  הפנימי של מסוף הניהול.
