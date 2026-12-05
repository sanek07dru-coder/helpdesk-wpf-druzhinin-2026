# Подтверждения проверки

unit-results.trx и unit-run.txt содержат фактический прогон 44 unit-тестов.
service-results.json и service-run.txt содержат 28 проверок сервисов на отдельной свежей PostgreSQL-базе.
red-high-test.txt и red-days-test.txt относятся к учебной инъекции дефектов в изолированную копию проекта.
green-after-test.txt подтверждает восстановление исходной логики.

Прогон через WPF-интерфейс и действия отладчика Visual Studio этими журналами не подтверждаются.

Для повтора сервисного прогона создайте отдельную базу с именем, начинающимся на helpdesk_report_, выполните schema.sql и seed.sql. Задайте ConnectionStrings__HelpDesk для этой тестовой базы и REPORT_OUTPUT для каталога журналов. Затем выполните dotnet run --project verification/ServiceChecks. Скрипт изменяет только тестовую базу и проверяет её имя до выполнения операций.
