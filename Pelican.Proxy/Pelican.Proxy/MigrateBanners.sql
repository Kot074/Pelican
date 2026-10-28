-- =============================================
-- Скрипт для миграции афиш — добавления GUID
-- =============================================
-- Выполнить этот скрипт в MySQL для добавления
-- GUID-комментариев в существующие афиши
-- =============================================

-- Сначала проверим, что есть в модулях 74 и 80
SELECT Id, 
       CASE 
           WHEN content LIKE '%<!-- banner_id:%' THEN '✓ Already has GUID'
           ELSE '✗ Needs migration'
       END as Status
FROM jos_modules 
WHERE Id IN (74, 80);

-- Для миграции через приложение, запустите метод из C#:
-- Run the existing banner migration through the Pelican.Proxy API.

-- ИЛИ выполните запрос через API:
-- POST http://localhost:7401/api/banners/migrate
-- (требуется реализовать endpoint)
