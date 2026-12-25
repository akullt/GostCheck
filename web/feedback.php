<?php
declare(strict_types=1);

/**
 * Приём формы обратной связи с сайта GostCheck.
 * Отправляет письмо на FEEDBACK_TO; файлы не сохраняются на диск.
 */

const FEEDBACK_TO = 'tls@tlsgostpsb.ru';
const FEEDBACK_MAX_FILE = 5 * 1024 * 1024;
const FEEDBACK_MAX_POST = 8 * 1024 * 1024;

// SMTP для отправки (HostiMan, тариф Free: mail() отключена на хостинге).
// Логин/пароль ящика можно задать переменными окружения процесса; иначе
// используются константы ниже (файл не публикуется как источник, доступ
// к нему есть только у владельца домена).
const SMTP_HOST = 'mail.tlsgostpsb.ru';
const SMTP_PORT = 465;
const SMTP_TIMEOUT = 20;
const SMTP_USER = 'tls@tlsgostpsb.ru';
const SMTP_PASS = '[removed]';

header('Content-Type: application/json; charset=utf-8');
header('Cache-Control: no-store');
header('X-Content-Type-Options: nosniff');

function fail(int $status, string $message): never
{
    http_response_code($status);
    echo json_encode(['ok' => false, 'error' => $message], JSON_UNESCAPED_UNICODE);
    exit;
}

function cut(string $value, int $max): string
{
    return function_exists('mb_substr')
        ? mb_substr($value, 0, $max, 'UTF-8')
        : substr($value, 0, $max);
}

function field(string $key, int $max, bool $multiline = false): string
{
    $value = $_POST[$key] ?? '';
    if (!is_string($value)) {
        return '';
    }
    if ($multiline) {
        $value = str_replace(["\r\n", "\r"], "\n", $value);
    }
    return cut(trim($value), $max);
}

function header_value(string $value): string
{
    return trim(preg_replace('/[\r\n]+/', ' ', $value) ?? '');
}

function upload_error_text(int $code): string
{
    return match ($code) {
        UPLOAD_ERR_INI_SIZE, UPLOAD_ERR_FORM_SIZE => 'Файл больше 5 МБ.',
        UPLOAD_ERR_PARTIAL => 'Файл загрузился не полностью. Попробуйте ещё раз.',
        UPLOAD_ERR_NO_FILE => 'Файл не выбран.',
        default => 'Не удалось загрузить файл. Попробуйте ещё раз.',
    };
}

if (($_SERVER['REQUEST_METHOD'] ?? '') !== 'POST') {
    fail(405, 'Метод не поддерживается.');
}

$allowedOrigins = [
    'https://tlsgostpsb.ru',
    'https://www.tlsgostpsb.ru',
    'http://tlsgostpsb.local',
    'http://www.tlsgostpsb.local',
];
$origin = $_SERVER['HTTP_ORIGIN'] ?? '';
if ($origin !== '' && !in_array($origin, $allowedOrigins, true)) {
    fail(403, 'Отправка с этого сайта запрещена.');
}

$postLength = (int) ($_SERVER['CONTENT_LENGTH'] ?? 0);
if ($postLength > FEEDBACK_MAX_POST) {
    fail(413, 'Сообщение или файл слишком большие.');
}

// Скрытое поле-приманка: обычный пользователь его не видит и не заполняет.
if (trim((string) ($_POST['website'] ?? '')) !== '') {
    fail(422, 'Не удалось отправить сообщение.');
}

$subject = header_value(field('subject', 200));
$message = field('message', 5000, true);
$name = header_value(field('name', 100));
$email = header_value(field('email', 120));
$phone = header_value(field('phone', 30));

if ($subject === '') {
    fail(422, 'Укажите тему сообщения.');
}
if ($message === '') {
    fail(422, 'Напишите текст сообщения.');
}
if ($name === '') {
    fail(422, 'Укажите имя.');
}
if ($email === '' && $phone === '') {
    fail(422, 'Укажите почту или телефон.');
}
if ($email !== '' && !filter_var($email, FILTER_VALIDATE_EMAIL)) {
    fail(422, 'Проверьте адрес почты.');
}
if ($phone !== '' && !preg_match('/^[+\d][\d\s()\-]{4,29}$/u', $phone)) {
    fail(422, 'Проверьте номер телефона.');
}

$attachment = null;
if (isset($_FILES['attachment']) && is_array($_FILES['attachment'])) {
    $file = $_FILES['attachment'];
    $error = (int) ($file['error'] ?? UPLOAD_ERR_NO_FILE);
    if ($error !== UPLOAD_ERR_NO_FILE) {
        if ($error !== UPLOAD_ERR_OK) {
            fail(422, upload_error_text($error));
        }
        $tmp = (string) ($file['tmp_name'] ?? '');
        if ($tmp === '' || !is_uploaded_file($tmp)) {
            fail(422, 'Не удалось загрузить файл.');
        }
        if ((int) ($file['size'] ?? 0) > FEEDBACK_MAX_FILE) {
            fail(422, 'Файл больше 5 МБ.');
        }

        $mime = '';
        if (class_exists('finfo')) {
            $finfo = new finfo(FILEINFO_MIME_TYPE);
            $mime = (string) $finfo->file($tmp);
        }
        $allowedTypes = [
            'image/png' => 'png',
            'image/jpeg' => 'jpg',
            'image/gif' => 'gif',
            'image/webp' => 'webp',
            'application/pdf' => 'pdf',
        ];
        if (!isset($allowedTypes[$mime])) {
            fail(422, 'Можно прикрепить только картинку или документ PDF.');
        }

        $data = file_get_contents($tmp);
        if ($data === false) {
            fail(500, 'Не удалось прочитать файл.');
        }
        $originalName = basename((string) ($file['name'] ?? 'file'));
        $safeName = preg_replace('/[^\p{L}\p{N}._ -]+/u', '_', $originalName) ?: '';
        $safeName = $safeName !== ''
            ? cut($safeName, 120)
            : 'file.' . $allowedTypes[$mime];

        $attachment = ['name' => $safeName, 'mime' => $mime, 'data' => $data];
    }
}

$boundary = '=_GostCheck_' . bin2hex(random_bytes(12));
$encodedSubject = '=?UTF-8?B?' . base64_encode('Обратная связь: ' . $subject) . '?=';
$encodedName = '=?UTF-8?B?' . base64_encode($name) . '?=';

$headers = [
    'MIME-Version: 1.0',
    'From: =?UTF-8?B?' . base64_encode('GostCheck — сайт') . '?= <' . FEEDBACK_TO . '>',
    'Content-Type: multipart/mixed; boundary="' . $boundary . '"',
    'X-Mailer: GostCheck-Site',
];
if ($email !== '') {
    $headers[] = 'Reply-To: ' . $encodedName . ' <' . $email . '>';
}

$referer = header_value((string) ($_SERVER['HTTP_REFERER'] ?? ''));
$text = implode("\r\n", [
    'Тема: ' . $subject,
    'Имя: ' . $name,
    'Почта: ' . ($email !== '' ? $email : 'не указана'),
    'Телефон: ' . ($phone !== '' ? $phone : 'не указан'),
    'Дата: ' . date('d.m.Y H:i:s'),
    'Страница: ' . ($referer !== '' ? $referer : 'не указана'),
    '',
    $message,
]);

$body = '--' . $boundary . "\r\n";
$body .= "Content-Type: text/plain; charset=UTF-8\r\n";
$body .= "Content-Transfer-Encoding: 8bit\r\n\r\n";
$body .= $text . "\r\n";

if ($attachment !== null) {
    $asciiName = preg_replace('/[^\x20-\x7E]/', '_', $attachment['name']) ?: 'file';
    $encodedFileName = rawurlencode($attachment['name']);
    $body .= '--' . $boundary . "\r\n";
    $body .= 'Content-Type: ' . $attachment['mime'] . '; name="' . $asciiName . "\"\r\n";
    $body .= "Content-Transfer-Encoding: base64\r\n";
    $body .= 'Content-Disposition: attachment; filename="' . $asciiName . '"; filename*=UTF-8\'\'' . $encodedFileName . "\r\n\r\n";
    $body .= chunk_split(base64_encode($attachment['data'])) . "\r\n";
}

$body .= '--' . $boundary . "--\r\n";

// Отправка через SMTPS (curl). Функция mail() на HostiMan отключена, поэтому
// письмо уходит напрямую на mail.tlsgostpsb.ru:465 с авторизацией ящиком.
// На боевом хостинге сертификат сервера SMTP самоподписанный — проверку
// сертификата отключаем (CURLOPT_SSL_VERIFYPEER=false), иначе отправка не пройдёт.
function smtp_send(string $to, string $subject, string $body, string $from): bool
{
    $user = getenv('GOSTCHECK_SMTP_USER');
    $pass = getenv('GOSTCHECK_SMTP_PASS');
    if ($user === false || $user === '') {
        $user = SMTP_USER;
    }
    if ($pass === false || $pass === '') {
        $pass = SMTP_PASS;
    }
    if ($user === '' || $pass === '') {
        return false;
    }

    $ch = curl_init('smtps://' . SMTP_HOST . ':' . SMTP_PORT);
    if ($ch === false) {
        return false;
    }
    curl_setopt_array($ch, [
        CURLOPT_TIMEOUT => SMTP_TIMEOUT,
        CURLOPT_MAIL_FROM => '<' . $from . '>',
        CURLOPT_MAIL_RCPT => [$to],
        CURLOPT_UPLOAD => true,
        CURLOPT_INFILESIZE => strlen($body),
        CURLOPT_USERNAME => $user,
        CURLOPT_PASSWORD => $pass,
        CURLOPT_SSL_VERIFYPEER => false,
        CURLOPT_SSL_VERIFYHOST => 0,
        CURLOPT_READFUNCTION => static function ($ch, $fd, $length) use (&$body, &$offset): string {
            $chunk = substr($body, $offset ?? 0, $length);
            $offset = ($offset ?? 0) + strlen($chunk);
            return $chunk;
        },
    ]);
    $offset = 0;
    $result = curl_exec($ch);
    $ok = $result !== false && curl_errno($ch) === 0;
    curl_close($ch);
    return $ok;
}

$sent = smtp_send(FEEDBACK_TO, $encodedSubject, $body, FEEDBACK_TO);

if (!$sent) {
    fail(500, 'Не удалось отправить сообщение. Попробуйте позже.');
}

echo json_encode(['ok' => true], JSON_UNESCAPED_UNICODE);
