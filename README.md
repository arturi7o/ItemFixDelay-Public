# ItemDelayFix

Утилита для отключения общего клиентского таймера использования предметов в Minecraft Bedrock **1.26.71.1** для Windows x64 (пакет **1.26.7101.0**). Сборка проверяет SHA-256 игрового EXE. Фикс может влиять на задержку при переключении предметов. Чтобы восстановить обычное поведение, выключи **Auto fix** и полностью перезапусти игру.

Разработчик — **`\dake`**.

## Запуск

1. Скачай [ItemDelayFix.exe](https://github.com/arturi7o/ItemFixDelay-Public/releases/latest/download/ItemDelayFix.exe).
2. Запусти Minecraft и открой ItemDelayFix.
3. Нажми **Apply fix**. Для автоматического применения включи **Auto fix**.

## Сборка

Нужны Windows x64 и .NET Framework 4.7.2.

    .\build.ps1
    .\tests\run.ps1

Готовый EXE находится в `bin\ItemDelayFix.exe`. Тесты используют отдельный тестовый процесс.

## Ссылки

- [Релизы Onix Compatible Appx](https://github.com/OnixClient/onix_compatible_appx/releases)
- [Discord разработчика](https://discord.com/users/509424078415724555)
