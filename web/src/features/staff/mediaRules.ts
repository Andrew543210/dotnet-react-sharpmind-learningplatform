const images = new Set(['image/png', 'image/jpeg', 'image/webp'])
const videos = new Set(['video/mp4', 'video/webm'])
// The same limits as the server, checked before a large file is sent only to be refused.
export function uploadProblem(file: File | null, transcript: string, captions: File | null = null) {
  if (!file || file.size === 0) return 'Оберіть файл.'
  if (captions && !videos.has(file.type)) return 'Субтитри можна додати лише до відео.'
  if (captions && (!captions.name.toLowerCase().endsWith('.vtt') || captions.size > 200_000))
    return 'Субтитри мають бути файлом WebVTT (.vtt) до 200 КБ.'
  if (images.has(file.type))
    return file.size > 5 * 1048576 ? 'Зображення має бути не більше 5 МіБ.' : ''
  if (!videos.has(file.type)) return 'Дозволено лише PNG, JPEG, WebP, MP4 та WebM.'
  if (file.size > 100 * 1048576) return 'Відео має бути не більше 100 МіБ.'
  return transcript.trim().length < 40
    ? 'Для відео додайте текстову версію або докладний конспект (від 40 символів).'
    : ''
}
