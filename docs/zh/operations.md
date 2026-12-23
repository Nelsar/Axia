---
title: 运维
parent: 中文
nav_order: 11
lang: zh
description: 运行 Nelsar.Axia：日志记录与日志转发、数据库与迁移、缓存以及备份。
---

# 运维

运行实例：日志、数据库、缓存与备份。

## 日志记录

通过 Serilog 输出结构化日志。日志接收器在 `Observability` 下切换（[参考](configuration.md#observability)）。

| 日志接收器 | 默认值 | 格式 |
| --- | --- | --- |
| 控制台（stdout） | 开启 | 紧凑 JSON；设置 `Console:Json=false` 可输出可读文本行 |
| 文件 | 开启 | 紧凑 JSON，`logs/axia-YYYYMMDD.json`，保留 14 天，单文件上限 128 MB |
| Logstash（HTTP 输入） | 关闭 | JSON 批次 |
| Grafana Loki | 关闭 | 带静态标签的推送 API |

### 日志事件包含的内容

每条日志事件都带有 `Application`、机器名，以及在请求期间的 `CorrelationId`。每个 HTTP 请求会写入一条汇总事件（方法、路径、状态码、耗时）。用例会记录其开始、结果和耗时，以及每一次授权决策。

### 不予记录的内容

- **机密信息**：名称看起来像机密的属性（`password`、`secret`、`token`、`key` 等）会在到达任何日志接收器之前被脱敏。
- **账号**：诊断日志中的登录名和 DN 会被掩码处理（`a***@example.org`）。审计日志会完整记录操作者，这正是它的用途。
- **SQL**：EF Core 的语句日志级别保持在 Warning。

### 追踪单个请求

每个响应都带有 `X-Correlation-ID` 响应头。在日志中按该值搜索：

```bash
grep '"CorrelationId":"8de46f75c14170e54aef7a3b7da50aae"' logs/axia-*.json | jq .
```

在 Kibana 中：`CorrelationId:"8de46f75…"`。在 Loki 中：`{app="nelsar-axia"} |= "8de46f75…"`。

客户端也可以在 `X-Correlation-ID` 中发送自己的 ID（简短的字母数字字符串），以便将 API 的日志与自身的日志关联起来。

### 日志转发

```bash
# ELK：可使用 Filebeat 追踪 logs/，或直接发送到 Logstash 的 HTTP 输入端
Observability__Logstash__Enabled=true
Observability__Logstash__Uri=http://logstash:8080
#   input { http { port => 8080 codec => json } }

# Grafana Loki
Observability__Loki__Enabled=true
Observability__Loki__Uri=http://loki:3100
Observability__Loki__Labels__app=nelsar-axia
Observability__Loki__Labels__env=prod
```

日志转发器会在内存中缓冲事件，并在目标不可用时丢弃最旧的事件，而不会拖慢 API。请保持文件接收器开启作为兜底。

### 日志级别

`Serilog:MinimumLevel`（参见[配置](configuration.md#serilog)）。如需更详细地查看 LDAP 通信流量，可将 `Nelsar.Axia` 调整为 `Debug`：

```bash
Serilog__MinimumLevel__Override__Nelsar.Axia=Debug
```

## 值得告警的警告日志

| 日志消息 | 含义 |
| --- | --- |
| `Directory … is reached over plain LDAP because its security is set to None` | 密码以明文形式在网络中传输。 |
| `Role mapping … names its group as '…' and grants … to nobody` | 按名称配置的旧版映射，已被忽略。 |
| `Error enumerating LDAP users/computers/… after N entries` | 列表查询被提前截断；系统会将其报告为不完整。通常是因为达到了服务器的大小或时间限制。 |
| `Request named provider …, which is neither an active row nor a configured section` | 客户端请求了一个不存在的目录。 |
| `No available LDAP endpoints found for …` | 某个目录的所有主机均不可达。 |
| `… refused after …`（Warning）并附带权限名称 | 有人尝试执行未被允许的操作；请查看审计日志。 |
| `Nelsar.Axia.Api terminated unexpectedly`（Fatal） | 启动失败；异常信息中说明了原因。 |

## 数据库

根据 `Database:Provider` 的配置，使用位于 `ConnectionStrings:DefaultConnection` 的 PostgreSQL 或 SQLite；参见[配置](configuration.md#database-与-connectionstrings)。两者的表结构相同。

| 表 | 存储内容 |
| --- | --- |
| `Providers` | 通过 API 添加的目录，包含加密后的绑定密码 |
| `RoleMappings` | 组 → 角色 |
| `RolePermissions` | 角色 → 权限 |
| `RateLimitSettings` | 按策略划分的速率限制 |
| `AuditEvents` | 审计日志（按时间建立索引） |
| `UserLookups` | ID → 地址映射，用于将用户 ID 反向解析到其目录条目 |
| `__EFMigrationsHistory` | 已应用的迁移。在 SQLite 上，旁边的 `__EFMigrationsLock` 是应用迁移时持有的锁；PostgreSQL 则直接锁定历史表本身。 |
| `LdapConfigurations`、`LdapAttributeMappings` | 遗留表。首次启动时会写入一行，但没有任何代码会读取它。 |

每次启动时，API 会按顺序执行以下步骤：

1. 校验 `Database`、`Jwt`、`Encryption`、`Ldap` 和 `RoleMappings` 配置。
2. 在迁移锁的保护下应用待处理的迁移——各自数据库对应的迁移集——使两个同时启动的实例不会重复应用它们。
3. 填充缺失的初始数据：来自 `RoleMappings:GroupDns` 的角色映射（仅在表为空时）、缺失的速率限制策略、默认角色权限（仅在表为空时），以及未使用的遗留 `LdapConfigurations` 行。
4. 将仍按名称编写的全局映射转换为配置中的 DN。
5. 为每一个仍按名称编写的映射记录日志。
6. 如果没有任何按 DN 配置的 Admin 映射，则拒绝继续启动。

初始化填充永远不会覆盖管理员已修改的内容。

### 备份与恢复

每次备份时请一并备份 `Encryption:Key`：缺少该密钥时，备份中存储的绑定密码将无法读取。目录自身的数据不保存在此数据库中；请使用目录自身的方式进行备份。

**PostgreSQL**：可在 API 运行时执行 `pg_dump`，恢复时使用 `pg_restore` 导入到一个空数据库中。

```bash
pg_dump --format=custom --file="/backups/nelsar-axia-$(date +%F).dump" "host=db.internal dbname=nelsar_axia user=nelsar_axia"
pg_restore --dbname="host=db.internal dbname=nelsar_axia user=nelsar_axia" --no-owner /backups/nelsar-axia-2026-10-20.dump
```

在快速入门中：`docker compose exec postgres pg_dump -U nelsar_axia --format=custom nelsar_axia > nelsar-axia.dump`。

**SQLite**：数据库是一个单文件（API 运行时还会伴有 `-wal`/`-shm` 文件）。请使用 SQLite 自带的备份方式进行一致性备份，或先停止 API 再复制该文件：

```bash
sqlite3 /data/nelsar-axia.db ".backup '/backups/nelsar-axia-$(date +%F).db'"
```

恢复任意一种数据库时，先停止 API，还原数据库，再启动 API。迁移会将较旧的备份升级到当前架构。

### 迁移到其他数据库

`copy-database` 可以将每张表从任意一个数据库复制到另一个数据库，无论两端使用的是哪种数据库引擎。0.3 之前版本中从 SQLite 起步的部署（当时所有部署均如此），正是通过这种方式迁移到 PostgreSQL。

它会复制到 API 当前配置所指向的数据库中，并按 API 的方式读取配置，因此操作步骤为：配置新数据库、复制、启动。

1. 停止 API。备份旧数据库。
2. 创建一个空的 PostgreSQL 数据库以及拥有该数据库的账号。
3. 将配置指向新数据库——设置 `Database__Provider=PostgreSql` 和 `ConnectionStrings__DefaultConnection`——但先不要启动 API：API 在首次启动时会初始化数据，而复制操作只能写入空数据库。
4. 使用相同配置运行镜像的 `copy-database` 命令，并指定旧数据库：

   ```bash
   docker run --rm --env-file axia.env -v /srv/nelsar-axia/data:/old:ro \
     ghcr.io/nelsar/axia-api:x.y.z copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
   ```

   从源码运行：`dotnet Nelsar.Axia.Api.dll copy-database --from-provider Sqlite --from "Data Source=…"`。

5. 启动 API。它会检测到表已完成迁移且已有数据，因此不会再次执行初始化填充。

其行为与拒绝执行的情况：

- 旧数据库会保持原样。如果是 SQLite 文件，程序会将其连同 `-wal` 文件（如果上次关闭时留下了该文件）一起复制到临时目录，从临时目录读取并在完成后删除副本，因此不会直接打开原文件，原文件所在的卷也可以以只读方式挂载。如果指定的 SQLite 路径不存在，则会报错，而不会新建一个空文件。
- 如果旧数据库的架构版本落后于当前版本，程序会拒绝复制。请先用当前版本搭配其原有的 `Database:Provider` 启动一次将其升级到最新架构，然后再复制。
- 如果目标数据库的任意一张表中已有数据行，程序会拒绝复制。
- 整个复制过程在单个事务中完成，并在提交前核对每张表的行数是否与旧数据库一致，因此一旦失败，目标数据库仍会保持原有的空状态。
- 绑定密码按其存储时的加密形式原样复制，因此新数据库需要使用相同的 `Encryption:Key`。

同一命令也可以将数据库迁回 SQLite，或在两个 PostgreSQL 服务器之间迁移。

**0.2 及更早版本的快速入门**：其 SQLite 数据库位于 `nelsar-axia_api-data` 卷中，新版快速入门已不再挂载该卷。如需保留其中的审计追踪记录，请在首次执行新版本的 `docker compose up` 之前运行：

```bash
docker compose up -d --wait postgres
docker compose run --rm -v nelsar-axia_api-data:/old:ro api copy-database --from-provider Sqlite --from "Data Source=/old/nelsar-axia.db"
docker compose up -d
```

### 审计日志保留

系统不会自动清理审计日志。每次登录和每次变更都会向该表新增一行。如需清理，在 PostgreSQL 上执行：

```sql
DELETE FROM "AuditEvents" WHERE "Timestamp" < '2025-01-01';
```

在 SQLite 上，时间戳以 UTC 文本存储：

```bash
sqlite3 /data/nelsar-axia.db "DELETE FROM AuditEvents WHERE Timestamp < '2025-01-01'; VACUUM;"
```

如需保留历史记录，请先导出后再删除。

## 缓存

以下是 API 缓存的所有内容及其缓存时长。在 API 之外做出的更改（直接在数据库中或目录中修改）最多经过以下延迟后即可生效。

| 缓存内容 | TTL |
| --- | --- |
| 调用方的权限（来自组成员身份与角色映射） | 30 秒 |
| 目录解析（使用哪个目录的哪台主机） | 30 秒；失败时 5 秒 |
| 速率限制设置 | 30 秒 |
| 用户 ID → 条目查找 | 30 分钟滑动过期 |

系统不会缓存目录对象本身：列表查询和查找操作始终直接向目录发起请求。

## 容量

- 全目录列表会读取整个目录（按 `UserSearchPageSize` 分页），再将结果分页返回给客户端。面对数万个条目时，单次列表查询会耗时数秒；每次翻页请求都会重复执行读取。
- 批量任务在后台工作线程中一次运行一个，逐行处理。
- 仅支持单实例部署；请通过垂直扩展提升容量。

## 重启

重启是安全的：令牌保持有效（令牌采用签名机制，而非存储在服务端），配置保存在数据库中。**排队中的批量任务会丢失**：重启后其状态端点将返回 `404`。请先等待正在运行的任务完成。
