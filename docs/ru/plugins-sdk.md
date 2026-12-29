---
title: Модули и Plugin SDK
parent: Русский
nav_order: 15
lang: ru
description: >-
  Архитектура расширяемых модулей Nelsar.Axia: горячая установка, подмена
  страниц и форм, модель безопасности, формат пакета .axia-pkg и Plugin SDK
  на C# и TypeScript.
---

# Модули и Plugin SDK (спецификация)

> [!NOTE]
> Это проектная спецификация (RFC) подсистемы модулей Nelsar.Axia. Она описывает
> целевые контракты, модель безопасности и жизненный цикл перед началом
> реализации ядра.

Система модулей позволяет сторонним разработчикам и интеграторам на **C# (.NET 10)**
и **TypeScript (React 19)** создавать пакеты `.axia-pkg`, устанавливать их «на горячую»
без перезапуска сервера, расширять бизнес-логику, добавлять новые разделы и
**полностью подменять или модифицировать существующие страницы и формы**.

---

## 1. Цели и ключевые возможности

1. **Горячая установка и обновление (Hot-Install):** загрузка, включение, выключение
   и удаление модуля через веб-консоль или каталог сервера без перезапуска API и
   без пересборки `frontend`.
2. **Полная подмена и модификация UI:**
   - Регистрация новых маршрутов и пунктов меню (`NAV_GROUPS`).
   - **Page Overrides:** полная замена встроенных страниц (например, `/users`)
     либо их обёртка с доступом к `OriginalPage`.
   - **UI Slots:** точечное добавление, скрытие и переопределение полей форм,
     колонок таблиц, вкладок карточек и действий строк.
3. **Расширение Backend:**
   - Динамические HTTP-эндпоинты под `/api/v1/plugins/{pluginId}/...`.
   - Хуки (Hooks) в MediatR-пайплайн ядра (до и после создания/изменения/удаления
     объектов каталога, валидация, запись дополнительных LDAP-атрибутов).
   - Собственные строковые разрешения (`mod.<pluginId>.<action>`), интегрированные
     в систему ролей и сопоставлений (`Roles` / `RoleMappings`).
4. **Безопасность по умолчанию:** криптографическая подпись пакетов, принцип
   наименьших привилегий (`IPluginHostContext`), защита экрана входа и паролей,
   полное аудирование в `AuditTrail`.

---

## 2. Формат пакета `.axia-pkg`

Пакет модуля представляет собой ZIP-архив с фиксированной структурой:

```text
my-company.hr-sync-1.0.0.axia-pkg
├── manifest.json           # Обязательный манифест модуля
├── manifest.sig            # Отсоединённая Ed25519-подпись manifest + контрольных сумм
├── backend/                # Опционально: серверная часть (.NET 10)
│   ├── MyPlugin.dll
│   └── ...                 # Зависимости, отсутствующие в хосте
├── frontend/               # Опционально: клиентский ES-модуль
│   ├── index.js            # Точка входа (Vite library mode, ESM)
│   └── style.css           # Опциональные стили
└── i18n/                   # Опциональные словари локализации
    ├── en.json
    └── ru.json
```

### Пример `manifest.json`

```json
{
  "id": "my-company.hr-sync",
  "name": "HR Directory Sync",
  "version": "1.0.0",
  "minAxiaVersion": "0.4.0",
  "author": "IT Integration Team",
  "backend": {
    "assembly": "backend/MyPlugin.dll",
    "entryType": "MyPlugin.HrSyncPlugin"
  },
  "frontend": {
    "entry": "frontend/index.js",
    "styles": ["frontend/style.css"]
  },
  "permissions": [
    "mod.my-company.hr-sync.view",
    "mod.my-company.hr-sync.sync"
  ],
  "capabilities": [
    "users.read",
    "users.attributes.write",
    "storage.kv"
  ],
  "ui": {
    "routes": ["/hr-sync"],
    "pageOverrides": ["/users"],
    "slots": ["users.form.fields", "users.detail.tabs"]
  }
}
```

---

## 3. Архитектура горячей установки (Hot-Install)

### 3.1. Backend (.NET 10)

Корневой `IServiceProvider` в ASP.NET Core после `builder.Build()` неизменяем,
а стандартный `ApplicationPartManager` для MVC-контроллеров удерживает ссылки на
типы и мешает выгрузке сборок. Поэтому горячая загрузка строится на трёх компонентах:

1. **`PluginLoadContext : AssemblyLoadContext(isCollectible: true)`**
   - Изолирует загрузку `backend/*.dll` конкретного модуля.
   - Общие контракты (`Nelsar.Axia.Contracts`, `Nelsar.Axia.PluginSdk`, общие системные
     библиотеки) резолвятся из контекста хоста (shared assemblies), чтобы типы совпадали.
   - При выключении или удалении модуля контекст выгружается (`Unload()`).

2. **Изолированный контейнер модуля (`PluginServiceProvider`)**
   - Каждый модуль получает собственный `IServiceCollection` / `IServiceProvider`.
   - Доступ к ядру осуществляется только через проксированный `IPluginHostContext`,
     учитывающий объявленные `capabilities`.

3. **`DynamicEndpointDataSource : EndpointDataSource`**
   - Регистрируется в роутинге ASP.NET Core при старте приложения.
   - При установке, включении, отключении или удалении модуля обновляет список
     эндпоинтов и сбрасывает `IChangeToken` (`NotifyChanged()`).
   - Новые маршруты `/api/v1/plugins/{pluginId}/...` начинают работать мгновенно
     без перезапуска процесса.

4. **`PluginHookRegistry`**
   - Хранит активные хуки (`IUserMutationHook` и др.), сгруппированные по `pluginId`.
   - MediatR-пайплайн (`LoggingBehaviour` → `AuditBehaviour` → `AuthorizationBehaviour`
     → `ValidationBehaviour` → **Hooks** → Handler) запрашивает активные хуки в рантайме.

### 3.2. Frontend (React 19 + Vite)

1. При загрузке приложения (и при изменении состояния модулей в UI) консоль
   запрашивает `GET /api/v1/plugins/runtime-manifest`.
2. Сервер возвращает список активных модулей, их права, пункты меню, метаданные
   слотов/переопределений и URL бандлов (`/plugins/{id}/{version}/index.js`).
3. Консоль загружает бандлы через нативный динамический `import(/* @vite-ignore */ url)`.
4. Хост предоставляет модулям общие зависимости (`react`, `react-dom`, UI-примитивы,
   `t()`, обёрнутый `apiClient`) через глобальный реестр хоста / `importmap`, поэтому
   бандл модуля не содержит дубликата React.
5. `PluginRegistryContext` обновляет:
   - `NavRegistry` (дополняет базовые `NAV_GROUPS`);
   - `PageRegistry` (роуты и `pageOverrides`);
   - `SlotRegistry` (расширения форм, таблиц, карточек).

---

## 4. Подмена страниц и модификация форм

### 4.1. Полная подмена страниц (`pageOverrides`)

Встроенные страницы регистрируются в `PageRegistry` с базовым приоритетом `0`.
Модуль может зарегистрировать переопределение с более высоким приоритетом:

- При переходе на маршрут (например, `/users`) роутер выбирает компонент с
  наивысшим приоритетом.
- Компонент модуля получает проп `OriginalPage`: он может **полностью заменить**
  страницу собственной реализацией или **обернуть** `OriginalPage` (например,
  добавить верхнюю панель, фильтры или контекст).
- Если два активных модуля претендуют на один маршрут, менеджер модулей
  подсвечивает конфликт и позволяет задать приоритет или отключить один из модулей.

### 4.2. Точечная модификация через слоты (`slots`)

Для сценариев, где не нужно переписывать всю страницу, ядро предоставляет
именованные слоты:

| Область | Примеры слотов | Что можно сделать |
| --- | --- | --- |
| Навигация | `sidebar.nav` | Добавить раздел или пункт меню |
| Дашборд | `dashboard.widgets` | Добавить карточку/виджет |
| Пользователи | `users.table.columns`, `users.row.actions` | Добавить колонку, действие в строке |
| Форма пользователя | `users.form.fields` | Добавить поля (доп. LDAP-атрибуты), скрыть или переопределить существующее поле по `fieldId` |
| Карточка пользователя | `users.detail.tabs` | Добавить новую вкладку |

---

## 5. Plugin SDK (C# и TypeScript)

### 5.1. C# SDK (`Nelsar.Axia.PluginSdk`)

Разработчик ссылается только на `Nelsar.Axia.PluginSdk` (и `Nelsar.Axia.Contracts`).

```csharp
using Nelsar.Axia.PluginSdk;
using Nelsar.Axia.Contracts.Modules;

namespace MyPlugin;

public sealed class HrSyncPlugin : IAxiaPlugin
{
    public void ConfigureServices(IServiceCollection services, IPluginHostContext host)
    {
        services.AddScoped<IUserMutationHook, HrEmployeeAttributeHook>();
    }

    public void MapEndpoints(IPluginEndpointBuilder endpoints)
    {
        endpoints.MapGet("/status", async (IPluginRequestContext ctx, CancellationToken ct) =>
        {
            ctx.RequirePermission("mod.my-company.hr-sync.view");
            return Results.Ok(new { status = "ready" });
        });
    }
}
```

#### Пример хука расширения пользователя

```csharp
public sealed class HrEmployeeAttributeHook : IUserMutationHook
{
    public Task OnBeforeCreateAsync(UserCreateHookContext context, CancellationToken ct)
    {
        // Чтение/валидация кастомного атрибута из ExtraAttributes
        if (context.ExtraAttributes.TryGetValue("employeeID", out var empId))
        {
            context.SetDirectoryAttribute("employeeID", empId?.ToString());
        }
        return Task.CompletedTask;
    }
}
```

### 5.2. TypeScript SDK (`@nelsar/axia-plugin-sdk`)

```tsx
import { defineAxiaPlugin } from "@nelsar/axia-plugin-sdk";

export default defineAxiaPlugin({
  id: "my-company.hr-sync",

  navItems: [
    {
      groupId: "directory",
      path: "/hr-sync",
      label: "hrSync.navTitle",
      icon: "⇄",
      permission: "mod.my-company.hr-sync.view",
    },
  ],

  routes: [
    {
      path: "/hr-sync",
      permission: "mod.my-company.hr-sync.view",
      component: () => import("./pages/HrSyncPage"),
    },
  ],

  // Пример: добавить поле в форму пользователя
  slots: {
    "users.form.fields": [
      {
        id: "hr-employee-id",
        order: 50,
        render: ({ values, onExtraChange }) => (
          <label>
            Employee ID
            <input
              value={String(values.extra?.employeeID ?? "")}
              onChange={(e) => onExtraChange("employeeID", e.target.value)}
            />
          </label>
        ),
      },
    ],
  },

  // Пример: полная подмена или обёртка страницы /users
  pageOverrides: {
    "/users": {
      priority: 100,
      component: ({ OriginalPage }) => (
        <div>
          <div className="hr-banner">Синхронизация с HR активна</div>
          <OriginalPage />
        </div>
      ),
    },
  },
});
```

---

## 6. Модель безопасности

Так как Nelsar.Axia работает с учётными записями Active Directory/LDAP и хранит
настройки провайдеров, система модулей проектируется по принципу **Zero Trust к стороннему коду**.

### 6.1. Контроль допуска (Admission Control)

- **Цифровая подпись пакетов (Ed25519):**
  - В `appsettings.json` настраивается `Plugins:RequireSignature` (в production — `true`
    по умолчанию) и `Plugins:TrustedPublicKeys`.
  - При загрузке проверяется подпись `manifest.sig` и SHA-256 всех файлов архива.
- **Переключатель горячей загрузки (`Plugins:AllowHotUpload`):**
  - Администратор развёртывания может отключить загрузку пакетов через веб-UI
    и разрешить только установку из защищённого каталога на сервере.
- **Право `plugins.manage`:** выделенное разрешение для управления модулями,
  не включаемое в базовые роли операторов.
- **Валидация архива:** защита от Zip Slip (path traversal), ограничение размера
  пакета, проверка формата `id` и запрет на коллизии маршрутов ядра.

### 6.2. Изоляция на Backend

> [!IMPORTANT]
> `AssemblyLoadContext` в .NET обеспечивает изоляцию загрузки и выгрузки, но
> не является песочницей уровня ОС. Поэтому защита строится сочетанием
> архитектурных границ, подписи пакетов и проверки сборок.

1. **Принцип наименьших привилегий (`IPluginHostContext`):**
   - Модуль **не получает** доступ к root `IServiceProvider`, `IConfiguration`,
     строкам подключения БД, ключам шифрования/JWT и сырому сервисному `LdapConnection`.
   - Все операции с каталогом проходят через фасадные модули (`IUsersModule` и др.)
     и стандартный MediatR-пайплайн (`AuthorizationBehaviour` → `PrivilegeGuard` →
     `AuditBehaviour`). Модуль не может обойти права текущего пользователя.
2. **Capabilities (разрешения в `manifest.json`):**
   - Модуль получает только те сервисы хоста, которые явно указаны в `capabilities`
     (например, `users.read`, `users.attributes.write`, `storage.kv`).
3. **Изолированное хранилище:**
   - Модулю предоставляется key-value/документное хранилище с изоляцией по `pluginId`,
     без прямого доступа к таблицам `Providers`, `RoleMappings` и `AuditLogs`.
4. **Статическая проверка сборок (для неподписанных/ограниченных сред):**
   - Инспекция IL/метаданных при установке на использование запрещённых API
     (`System.Diagnostics.Process`, `System.Runtime.InteropServices`, динамическая
     генерация кода) при отсутствии флага доверия.

### 6.3. Защита критичных экранов и Frontend

1. **Запрет подмены аутентификации:**
   - В `pageOverrides` и маршрутизаторе на уровне ядра запрещено переопределять
     `/login` и экраны ввода/смены пароля администратора, чтобы исключить фишинговую
     подмену формы входа.
   - В хуки создания/обновления пользователя не передаются сырые пароли в открытом виде,
     если для этого нет явного системного разрешения.
2. **Same-Origin и CSP (`SecurityHeadersMiddleware`):**
   - Скрипты модулей раздаются только с собственного origin Axia (`/plugins/...`),
     политика `script-src` не ослабляется до `unsafe-eval` или внешних доменов.
3. **Изоляция API-клиента:**
   - Модуль работает через обёрнутый `apiClient`, не имеющий прямого доступа к
     сырым токенам авторизации.
4. **Safe Mode (`?safeMode=1`) и `ErrorBoundary`:**
   - Каждый компонент модуля в `pageOverrides` и `slots` обёрнут в `ErrorBoundary`.
   - При критическом сбое пользователь может переключиться на оригинальную страницу
     или открыть консоль с `?safeMode=1` для отключения проблемного модуля.

### 6.4. Аудит

Все события жизненного цикла (`plugin.install`, `plugin.signature_rejected`,
`plugin.enable`, `plugin.disable`, `plugin.uninstall`) и действия через
`IPluginHostContext` фиксируются в `AuditTrail` с указанием `pluginId`, SHA-256
хэша пакета и `ActingUser`.

---

## 7. Поэтапный план реализации

1. **Этап 1 — Фундамент прав и контрактов:** переход от закрытого перечисления
   `Permission` к расширяемым строковым идентификаторам и добавление `ExtraAttributes`
   в контракты мутаций.
2. **Этап 2 — Backend Plugin Host и `Nelsar.Axia.PluginSdk`:** `PluginLoadContext`,
   `DynamicEndpointDataSource`, `PluginHookRegistry`, изолированное KV-хранилище,
   проверка подписи Ed25519 и API `/api/v1/plugins`.
3. **Этап 3 — Frontend Registry и UI-слоты:** `PageRegistry` (с `pageOverrides` и
   `OriginalPage`), `NavRegistry`, `SlotRegistry`, `ErrorBoundary`, `?safeMode=1` и
   экран управления модулями в админке.
4. **Этап 4 — Эталонный модуль и шаблоны:** рабочий пример модуля (C# + TypeScript)
   и шаблон проекта для разработчиков.
