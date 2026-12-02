import {useState, useEffect} from 'react';
import type {QuizDetails} from "../types.ts";
import AddQuestionForm from "./AddQuestionForm";
import GenerateQuestionsByAiForm from "./GenerateQuestionsByAiForm.tsx";

type QuizDetailsViewProps = {
    quizId: number;
    onBack: () => void;
}

function QuizDetailsView({quizId, onBack}: QuizDetailsViewProps) {
    const [quiz, setQuiz] = useState<QuizDetails | null>(null);
    const [loading, setLoading] = useState<boolean>(true);
    const [error, setError] = useState<string | null>(null);
    const [deleteError, setDeleteError] = useState<string | null>(null);
    const [generateQuestionsByAi,setGenerateQuestionsByAi] = useState<boolean>(false);
    const [refreshKey, setRefreshKey] = useState<number>(0);
    const [editingQuestionId, setEditingQuestionId] = useState<number | null>(null);
    useEffect(() => {
        async function load() {
            try {
                const response = await fetch(`/api/quizzes/${quizId}`)
                if (!response.ok) throw new Error("Failed to load");
                const data: QuizDetails = await response.json();
                setQuiz(data);
            } catch {
                setError('Failed to load quiz');
            } finally {
                setLoading(false);
            }
        }

        load();
    }, [quizId, refreshKey]);

    async function handleDelete(questionId: number) {
        try {
            setDeleteError(null);
            if (!window.confirm("Delete this question?")) return;
            const response = await fetch(`/api/quizzes/${quizId}/questions/${questionId}`, {method: 'DELETE'});
            if (!response.ok) throw new Error("Failed to delete");
            setRefreshKey(k => k + 1);
        } catch {
            setDeleteError('Failed to delete');
        }
    }
    async function handleDeleteQuiz(quizId: number) {
        try {
            setDeleteError(null);
            if (!window.confirm("Delete this quiz?")) return;
            const response = await fetch(`/api/quizzes/${quizId}`, {method: 'DELETE'});
            if (!response.ok) throw new Error("Failed to delete");
            onBack()
        } catch{
            setDeleteError('Failed to delete');
        }
    }
    if (loading) return <div>Loading...</div>;
    if (error) return <div>{error}</div>;
    if (quiz === null) return <div>No quiz found</div>;
    return (
        <div className="card">
            <div className="questionHeader">
            <button onClick={onBack}>← Back</button>
            <button onClick={() => handleDeleteQuiz(quiz.id)}>Delete</button>
            </div>
            <button className="generateQuestionsByAiButton" onClick={() => setGenerateQuestionsByAi(true)}>Generate questions by AI</button>
            {generateQuestionsByAi ? <GenerateQuestionsByAiForm quizId={quizId} onCreated={() => setRefreshKey(k => k + 1)}></GenerateQuestionsByAiForm> : null}
            <h1>{quiz.title}</h1>
            {quiz.description && <p>{quiz.description}</p>}
            {deleteError && <p>{deleteError}</p>}
            {quiz.questions.length > 0 ? (
                <ul className="questionList">
                    {quiz.questions.map(q => (
                        <li key={q.id}>
                            {editingQuestionId !== q.id ? (
                                    <div>
                                        <div className="questionHeader">
                                            <span>{q.content}</span>
                                            <span>
                                        <button className="smallButton"
                                                onClick={() => handleDelete(q.id)}>Delete</button>
                                        <button className="smallButton"
                                                onClick={() => setEditingQuestionId(q.id)}>Edit</button>
                                                </span>
                                        </div>
                                        <ul className="questionAnswers">
                                            {q.answers.map(a => (
                                                <li key={a.id} className={a.isCorrect ? "___" : ""}>
                                                    {a.content}
                                                </li>
                                            ))}
                                        </ul>
                                    </div>)
                                : (<div>
                                        <AddQuestionForm question={q} quizId={quiz.id} onCreated={() => {
                                            setRefreshKey(k => k + 1);
                                            setEditingQuestionId(null)
                                        }}/>
                                        <button onClick={() => setEditingQuestionId(null)}>Cancel</button>
                                    </div>
                                )}
                        </li>
                    ))}
                </ul>
            ) : (
                <p>No questions yet.</p>
            )}
            {generateQuestionsByAi ? null : <AddQuestionForm quizId={quiz.id} onCreated={() => setRefreshKey(k => k + 1)}/>}
        </div>
    );
};

export default QuizDetailsView;