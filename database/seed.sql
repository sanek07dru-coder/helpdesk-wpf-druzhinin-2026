BEGIN;

INSERT INTO employees (id, full_name, position, department) VALUES
    (1, 'Ирина Соколова', 'Диспетчер', 'Эксплуатация'),
    (2, 'Алексей Орлов', 'Инженер', 'Техническая служба'),
    (3, 'Анна Кузнецова', 'Техник', 'Техническая служба');

INSERT INTO equipment (id, inventory_number, name, department) VALUES
    (1, 'INV-001', 'Сетевой принтер', 'Бухгалтерия'),
    (2, 'INV-002', 'Источник бесперебойного питания', 'Серверная'),
    (3, 'INV-003', 'Рабочая станция', 'Эксплуатация');

INSERT INTO tickets (id, author_id, equipment_id, assignee_id, title, description, priority, status, created_at) VALUES
    (42, 1, 2, 2, 'ИБП сигнализирует о перегрузке', 'Проверить нагрузку и состояние аккумулятора.', 'Critical', 'New', now() - interval '5 hours'),
    (43, 1, 1, 2, 'Принтер зажёвывает бумагу', 'Замятие происходит в первом лотке.', 'High', 'InProgress', now() - interval '2 hours'),
    (44, 1, 3, 2, 'Рабочая станция выключается', 'Заменён блок питания.', 'Normal', 'Resolved', now() - interval '1 day'),
    (45, 1, 1, 2, 'Печать с полосами', 'Заменён картридж, тестовая страница распечатана.', 'Low', 'Closed', now() - interval '2 days'),
    (46, 1, 3, NULL, 'Проверить монитор', 'Заявка отменена по просьбе автора.', 'Normal', 'Cancelled', now() - interval '3 days');

INSERT INTO ticket_status_history (ticket_id, from_status, to_status, changed_by_id, changed_at) VALUES
    (43, 'New', 'InProgress', 2, now() - interval '90 minutes'),
    (44, 'New', 'InProgress', 2, now() - interval '23 hours'),
    (44, 'InProgress', 'Resolved', 2, now() - interval '20 hours'),
    (45, 'New', 'InProgress', 2, now() - interval '47 hours'),
    (45, 'InProgress', 'Resolved', 2, now() - interval '46 hours'),
    (45, 'Resolved', 'Closed', 1, now() - interval '44 hours'),
    (46, 'New', 'Cancelled', 1, now() - interval '70 hours');

INSERT INTO comments (ticket_id, author_id, created_at, body) VALUES
    (43, 2, now() - interval '1 hour', 'Проверю ролики подачи бумаги.');

SELECT setval(pg_get_serial_sequence('employees', 'id'), (SELECT max(id) FROM employees));
SELECT setval(pg_get_serial_sequence('equipment', 'id'), (SELECT max(id) FROM equipment));
SELECT setval(pg_get_serial_sequence('tickets', 'id'), (SELECT max(id) FROM tickets));

COMMIT;
