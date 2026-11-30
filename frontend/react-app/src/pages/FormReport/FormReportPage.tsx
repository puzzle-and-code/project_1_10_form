import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router';
import { Alert, Button, Card, Spinner } from '@heroui/react';
import { getFormById, getFormReport, getFormsError, type FormReportResponse } from '../../api/forms';

const dateFormatter = new Intl.DateTimeFormat('ru-RU', { dateStyle: 'medium', timeStyle: 'short' });

export default function FormReportPage() {
  const { id = '' } = useParams();
  const [title, setTitle] = useState('Отчёт');
  const [rows, setRows] = useState<FormReportResponse[] | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    setRows(null);
    setError(null);
    Promise.all([getFormById(id), getFormReport(id)])
      .then(([form, report]) => {
        if (!controller.signal.aborted) {
          setTitle(form.title);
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
          <h1 className="text-2xl font-semibold">{title}</h1>
        </div>
        <Button variant="secondary" onPress={() => history.back()}>Назад к форме</Button>
      </div>
      <p className="text-sm">
        <Link className="underline" to={`/forms/${encodeURIComponent(id)}`}>Открыть форму</Link>
      </p>
      {rows === null && !error && <div role="status" className="flex items-center gap-3"><Spinner />Загружаем ответы…</div>}
      {error && <Alert status="danger"><Alert.Indicator /><Alert.Content><Alert.Description>{error}</Alert.Description></Alert.Content></Alert>}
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
