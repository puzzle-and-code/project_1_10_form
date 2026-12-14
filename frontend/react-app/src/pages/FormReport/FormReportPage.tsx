import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router';
import { Alert, Button, Card, Spinner } from '@heroui/react';
import { downloadFormReport, getFormById, getFormReport, getFormsError, type FormDto, type FormReportResponse } from '../../api/forms';

const dateFormatter = new Intl.DateTimeFormat('ru-RU', { dateStyle: 'medium', timeStyle: 'short' });

export default function FormReportPage() {
  const { id = '' } = useParams();
  return <FormReport key={id} id={id} />;
}

function FormReport({ id }: { id: string }) {
  const [form, setForm] = useState<FormDto | null>(null);
  const [rows, setRows] = useState<FormReportResponse[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [downloadError, setDownloadError] = useState<string | null>(null);
  const [isDownloading, setIsDownloading] = useState(false);
  const canDownload = form?.status === 'published' || form?.status === 'closed';

  async function handleDownload() {
    if (isDownloading) return;
    setIsDownloading(true);
    setDownloadError(null);
    try {
      const file = await downloadFormReport(id);
      const url = URL.createObjectURL(file);
      const link = document.createElement('a');
      link.href = url;
      link.download = `responses-${id}.xlsx`;
      document.body.append(link);
      try {
        link.click();
      } finally {
        link.remove();
        window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      }
    } catch (cause) {
      setDownloadError(getFormsError(cause));
    } finally {
      setIsDownloading(false);
    }
  }

  useEffect(() => {
    const controller = new AbortController();
    Promise.all([getFormById(id), getFormReport(id)])
      .then(([form, report]) => {
        if (!controller.signal.aborted) {
          setForm(form);
          setRows(report);
        }
      })
      .catch(cause => {
        if (!controller.signal.aborted) setError(getFormsError(cause));
      });
    return () => controller.abort();
  }, [id]);

  return (
    <section className="flex flex-col gap-5 py-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <p className="text-sm text-muted">Отчёт по ответам</p>
          <h1 className="text-2xl font-semibold">{form?.title ?? 'Отчёт'}</h1>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button variant="secondary" onPress={() => history.back()}>Назад к форме</Button>
          {canDownload && (
            <Button isPending={isDownloading} onPress={handleDownload}>
              {isDownloading ? 'Скачиваем…' : 'Скачать Excel'}
            </Button>
          )}
        </div>
      </div>
      <p className="text-sm">
        <Link className="underline" to={`/forms/${encodeURIComponent(id)}`}>Открыть форму</Link>
      </p>
      {rows === null && !error && <div role="status" className="flex items-center gap-3"><Spinner />Загружаем ответы…</div>}
      {error && <Alert status="danger"><Alert.Indicator /><Alert.Content><Alert.Description>{error}</Alert.Description></Alert.Content></Alert>}
      {downloadError && (
        <Alert role="alert" status="danger">
          <Alert.Indicator />
          <Alert.Content>
            <Alert.Title>Не удалось скачать Excel</Alert.Title>
            <Alert.Description>{downloadError}</Alert.Description>
          </Alert.Content>
        </Alert>
      )}
      {rows?.length === 0 && <Card className="p-6"><p>Пока никто не отправил ответы.</p></Card>}
      {rows?.map((row, index) => (
        <Card key={row.responseId} className="gap-3 p-6">
          <div className="flex flex-wrap items-baseline justify-between gap-2">
            <h2 className="text-lg font-semibold">{index + 1}. {row.respondentName || 'Без ФИО'}</h2>
            <time className="text-sm text-muted" dateTime={row.submittedAt}>
              {Number.isFinite(Date.parse(row.submittedAt)) ? dateFormatter.format(new Date(row.submittedAt)) : row.submittedAt}
            </time>
          </div>
          <dl className="flex flex-col gap-3">
            {row.answers.map(answer => (
              <div key={answer.questionId}>
                <dt className="text-sm text-muted">{answer.questionText}</dt>
                <dd className="whitespace-pre-wrap">{answer.value || 'Нет ответа'}</dd>
              </div>
            ))}
          </dl>
        </Card>
      ))}
    </section>
  );
}
